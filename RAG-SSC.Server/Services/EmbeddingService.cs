using Microsoft.Extensions.AI;
using RAG_SSC.Server.Repositories;

namespace RAG_SSC.Server.Services;

/// <summary>Gives every stored chunk that lacks a vector one.</summary>
public class EmbeddingService(
    DocumentRepository repository, IEmbeddingGenerator<string, Embedding<float>> generator)
{
    // Hosted APIs limit how many texts one request may hold.
    private const int BatchSize = 50;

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
            var embeddings = await generator.GenerateAsync(
                batch.Select(chunk => chunk.ToEmbeddingText()), cancellationToken: cancellationToken);

            for (var i = 0; i < batch.Length; i++)
            {
                batch[i].Embedding = embeddings[i].Vector.ToArray();
            }

            await repository.SaveChangesAsync(cancellationToken);
            embedded += batch.Length;
        }

        return embedded;
    }
}
