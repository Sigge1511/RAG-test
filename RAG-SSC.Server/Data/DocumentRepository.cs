using Microsoft.EntityFrameworkCore;
using RAG_SSC.Server.Models;

namespace RAG_SSC.Server.Data;

/// <summary>The database queries for documents.</summary>
public class DocumentRepository(KnowledgeDbContext db)
{
    /// <summary>Returns the document with its chunks, or null if the file name is unknown.</summary>
    public Task<Document?> FindByFileNameAsync(string fileName, CancellationToken cancellationToken) =>
        db.Documents
            .Include(document => document.Chunks)
            .FirstOrDefaultAsync(document => document.FileName == fileName, cancellationToken);

    public void Add(Document document) => db.Documents.Add(document);

    /// <summary>Saves all pending changes in one transaction.</summary>
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
