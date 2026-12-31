namespace RAG_SSC.Server.Models;

/// <summary>
/// A piece of a source document, small enough to be searched and cited on its own.
/// </summary>
public class DocumentChunk
{
    public int Id { get; set; }

    public int DocumentId { get; set; }

    public Document Document { get; set; } = null!;

    /// <summary>The position of the chunk within its document, starting at 0.</summary>
    public int ChunkIndex { get; set; }

    public required string SourceSection { get; set; }

    public required string Content { get; set; }

    /// <summary>The embedding of <see cref="ToEmbeddingText"/>. Null until the chunk has been embedded.</summary>
    public float[]? Embedding { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;





    /// <summary>
    /// The text to embed. A short chunk says too little on its own, so the document title and the
    /// section heading are put in front of it. <see cref="Document"/> must be loaded.
    /// </summary>
    public string ToEmbeddingText()
    {
        // A PDF section is only a page number, which says nothing about the content.
        var hasHeading = Document.ContentType != "application/pdf" && SourceSection != Document.Title;

        return hasHeading
            ? $"{Document.Title}\n{SourceSection}\n\n{Content}"
            : $"{Document.Title}\n\n{Content}";
    }
}
