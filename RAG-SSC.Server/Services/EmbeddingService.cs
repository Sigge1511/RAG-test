using System.ClientModel;
using Microsoft.Extensions.AI;
using RAG_SSC.Server.Repositories;

namespace RAG_SSC.Server.Services;

/// <summary>Gives every stored chunk that lacks a vector one.</summary>
public class EmbeddingService(
    DocumentRepository repository, IEmbeddingGenerator<string, Embedding<float>> generator)
{
    // Gemini's free tier embeds 30,000 tokens per minute. A batch of 20 chunks stays below that.
    private const int BatchSize = 20;

    private const int Attempts = 6;

    private static readonly TimeSpan QuotaPause = TimeSpan.FromSeconds(20);

    /// <summary>Returns how many chunks were embedded.</summary>
    public async Task<int> EmbedMissingChunksAsync(CancellationToken cancellationToken = default)
    {
        var documents = await repository.FindWithUnembeddedChunksAsync(cancellationToken);
        var chunks = documents.SelectMany(document => document.Chunks).Where(chunk => chunk.Embedding is null);
        var embedded = 0;

        // A batch takes chunks from several documents, since free tiers limit the number of requests.
        // Every batch is saved on its own, so a failing API call keeps what is already done.
        foreach (var batch in chunks.Chunk(BatchSize))
        {
            var embeddings = await GenerateAsync(
                batch.Select(chunk => chunk.ToEmbeddingText()), cancellationToken);

            for (var i = 0; i < batch.Length; i++)
            {
                batch[i].Embedding = embeddings[i].Vector.ToArray();
            }

            await repository.SaveChangesAsync(cancellationToken);
            embedded += batch.Length;
        }

        return embedded;
    }

    /// <summary>Waits and tries again when the quota for this minute is used up.</summary>
    private async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> texts, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await generator.GenerateAsync(texts, cancellationToken: cancellationToken);
            }
            catch (ClientResultException exception) when (exception.Status == 429 && attempt < Attempts)
            {
                await Task.Delay(QuotaPause, cancellationToken);
            }
        }
    }
}
