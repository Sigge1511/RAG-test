using System.Security.Cryptography;
using System.Text.Json.Serialization;
using RAG_SSC.Server.Models;
using RAG_SSC.Server.Repositories;

namespace RAG_SSC.Server.Services;

[JsonConverter(typeof(JsonStringEnumConverter<IngestionStatus>))]
public enum IngestionStatus
{
    Created,
    Updated,
    Unchanged
}

public record IngestionResult(IngestionStatus Status, int DocumentId, int ChunkCount);

/// <summary>
/// Takes a file as a stream and a name, so that an upload endpoint can pass it straight on.
/// </summary>
public class DocumentIngestionService(
    DocumentRepository repository, DocumentTextExtractor textExtractor, ChunkingService chunkingService)
{
    /// <exception cref="InvalidDataException">The file is not a supported document with readable text.</exception>
    public async Task<IngestionResult> IngestAsync(
        Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        // An uploaded file name may contain a path. Only the name itself is kept.
        var name = Path.GetFileName(fileName);

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var file = buffer.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(file));

        var document = await repository.FindByFileNameAsync(name, cancellationToken);
        if (document?.ContentHash == hash)
        {
            return new IngestionResult(IngestionStatus.Unchanged, document.Id, document.Chunks.Count);
        }

        var extracted = textExtractor.Extract(file, name);
        var chunks = chunkingService.Split(extracted.Sections);
        if (chunks.Count == 0)
        {
            // Saving it would look like a success, but no search could ever find it.
            throw new InvalidDataException("No text was found in the document. Scanned PDFs without a text layer are not supported.");
        }

        var status = document is null ? IngestionStatus.Created : IngestionStatus.Updated;

        if (document is null)
        {
            document = new Document
            {
                FileName = name,
                Title = extracted.Title,
                OriginalFile = file,
                ContentType = extracted.ContentType,
                ContentHash = hash
            };
            repository.Add(document);
        }
        else
        {
            // Keeping the same row keeps the id, so existing links to the document still work.
            document.Title = extracted.Title;
            document.OriginalFile = file;
            document.ContentType = extracted.ContentType;
            document.ContentHash = hash;
            document.Chunks.Clear();
        }

        document.Chunks.AddRange(chunks.Select((chunk, index) => new DocumentChunk
        {
            ChunkIndex = index,
            SourceSection = chunk.SourceSection,
            Content = chunk.Content
        }));

        await repository.SaveChangesAsync(cancellationToken);
        return new IngestionResult(status, document.Id, chunks.Count);
    }
}
