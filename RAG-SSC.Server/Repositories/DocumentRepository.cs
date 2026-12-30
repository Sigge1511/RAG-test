using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using RAG_SSC.Server.Data;
using RAG_SSC.Server.Models;

namespace RAG_SSC.Server.Repositories;

/// <summary>The database queries for documents.</summary>
public class DocumentRepository(KnowledgeDbContext db)
{
    /// <summary>Returns the document with its chunks, or null if the file name is unknown.</summary>
    public Task<Document?> FindByFileNameAsync(string fileName, CancellationToken cancellationToken) =>
        db.Documents
            .Include(document => document.Chunks)
            // Otherwise the original file is sent once for every chunk.
            .AsSplitQuery()
            .FirstOrDefaultAsync(document => document.FileName == fileName, cancellationToken);

    /// <summary>Returns one document with its chunks that lack a vector, or null when none are left.</summary>
    public Task<Document?> FindWithUnembeddedChunksAsync(CancellationToken cancellationToken) =>
        db.Documents
            .Where(document => document.Chunks.Any(chunk => chunk.Embedding == null))
            .Include(document => document.Chunks.Where(chunk => chunk.Embedding == null))
            .OrderBy(document => document.Id)
            // Otherwise the original file is sent once for every chunk.
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Returns the chunks nearest to the vector, nearest first, as compared by pgvector.</summary>
    public Task<List<SearchResult>> FindNearestChunksAsync(
        float[] vector, int count, CancellationToken cancellationToken)
    {
        var target = new Vector(vector);

        return db.DocumentChunks
            .Where(chunk => chunk.Embedding != null)
            .OrderBy(chunk => chunk.Embedding!.CosineDistance(target))
            .Take(count)
            .Select(chunk => new SearchResult(
                chunk.DocumentId,
                chunk.Document.FileName,
                chunk.Document.Title,
                chunk.SourceSection,
                chunk.Content,
                // pgvector gives the cosine distance, which is 1 - similarity.
                1 - chunk.Embedding!.CosineDistance(target)))
            .ToListAsync(cancellationToken);
    }

    public void Add(Document document) => db.Documents.Add(document);

    /// <summary>Saves all pending changes in one transaction.</summary>
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
