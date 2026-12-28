namespace RAG_SSC.Domain;

/// <summary>
/// A piece of a source document, small enough to be searched and cited on its own.
/// </summary>
public class DocumentChunk
{
    public int Id { get; set; }

    public required string DocumentTitle { get; set; }

    public required string SourceSection { get; set; }

    public required string Content { get; set; }

    /// <summary>The embedding of <see cref="Content"/>. Null until the chunk has been embedded.</summary>
    public float[]? Embedding { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
