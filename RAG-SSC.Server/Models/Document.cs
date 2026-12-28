namespace RAG_SSC.Server.Models;

/// <summary>
/// An uploaded source document. The original file is kept so that an answer can link to it.
/// </summary>
public class Document
{
    public int Id { get; set; }

    public required string FileName { get; set; }

    public required string Title { get; set; }

    /// <summary>The file exactly as it was uploaded.</summary>
    public required byte[] OriginalFile { get; set; }

    /// <summary>The media type to serve <see cref="OriginalFile"/> as.</summary>
    public required string ContentType { get; set; }

    /// <summary>SHA-256 of <see cref="OriginalFile"/>, used to tell whether a re-upload has changed.</summary>
    public required string ContentHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<DocumentChunk> Chunks { get; } = [];
}
