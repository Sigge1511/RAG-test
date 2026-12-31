namespace RAG_SSC.Server.Models;

/// <summary>A chunk that matched a search, with what is needed to show where it came from.</summary>
/// <param name="Score">The cosine similarity to the query. Higher is closer.</param>
public record SearchResult(
    int ChunkId,
    int DocumentId,
    string FileName,
    string Title,
    string SourceSection,
    string Content,
    double Score);
