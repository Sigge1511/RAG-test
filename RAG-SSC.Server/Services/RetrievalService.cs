using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using RAG_SSC.Server.Models;
using RAG_SSC.Server.Repositories;

namespace RAG_SSC.Server.Services;

/// <summary>The "Retrieval" section of the settings.</summary>
public class RetrievalOptions
{
    /// <summary>
    /// The lowest cosine similarity for a chunk to count as a match by meaning. The right value depends on
    /// the model. Matches by words are not held to it.
    /// </summary>
    public double MinScore { get; set; } = 0.60;

    public int MaxResults { get; set; } = 10;
}

/// <summary>
/// Hybrid search: one search by meaning (vectors) and one by words, combined into a single ranking.
/// </summary>
public class RetrievalService(
    DocumentRepository repository,
    IEmbeddingGenerator<string, Embedding<float>> generator,
    IOptions<RetrievalOptions> options)
{
    // The usual constant in reciprocal rank fusion. It keeps the very first places from deciding alone.
    private const int RankConstant = 60;

    /// <summary>Returns the chunks that match the query best. Empty when neither search finds any.</summary>
    public async Task<IReadOnlyList<SearchResult>> SearchAsync(
        string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var vector = (await generator.GenerateVectorAsync(query, cancellationToken: cancellationToken)).ToArray();

        // Each search hands in more than is kept, so that a chunk low in one can still be lifted by the other.
        var candidates = options.Value.MaxResults * 2;
        var byMeaning = (await repository.FindNearestChunksAsync(vector, candidates, cancellationToken))
            .Where(result => result.Score >= options.Value.MinScore)
            .ToList();
        // No similarity threshold here: a case number or a name is found by its letters, not its meaning.
        var byWords = await repository.FindByWordsAsync(query, vector, candidates, cancellationToken);

        return Fuse(byMeaning, byWords).Take(options.Value.MaxResults).ToList();
    }

    // Reciprocal rank fusion: a chunk scores by its place in each list, so the two kinds of score,
    // which cannot be compared, never have to be.
    private static IEnumerable<SearchResult> Fuse(params IReadOnlyList<SearchResult>[] rankings) =>
        rankings
            .SelectMany(ranking => ranking.Select((result, place) =>
                (Result: result, Points: 1.0 / (RankConstant + place + 1))))
            .GroupBy(entry => entry.Result.ChunkId)
            .OrderByDescending(group => group.Sum(entry => entry.Points))
            .Select(group => group.First().Result);
}
