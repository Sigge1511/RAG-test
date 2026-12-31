using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using RAG_SSC.Server.Models;
using RAG_SSC.Server.Repositories;

namespace RAG_SSC.Server.Services;

/// <summary>The "Retrieval" section of the settings.</summary>
public class RetrievalOptions
{
    /// <summary>Chunks with a lower cosine similarity are left out. The right value depends on the model.</summary>
    public double MinScore { get; set; } = 0.70;

    public int MaxResults { get; set; } = 5;
}

public class RetrievalService(
    DocumentRepository repository,
    IEmbeddingGenerator<string, Embedding<float>> generator,
    IOptions<RetrievalOptions> options)
{
    /// <summary>Returns the chunks closest to the query, best first. Empty when nothing is close enough.</summary>
    public async Task<IReadOnlyList<SearchResult>> SearchAsync(
        string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var vector = await generator.GenerateVectorAsync(query, cancellationToken: cancellationToken);
        var nearest = await repository.FindNearestChunksAsync(
            vector.ToArray(), options.Value.MaxResults, cancellationToken);

        return nearest.Where(result => result.Score >= options.Value.MinScore).ToList();
    }
}
