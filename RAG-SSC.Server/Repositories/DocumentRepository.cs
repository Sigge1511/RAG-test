using System.Linq.Expressions;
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

    /// <summary>Returns the documents that have chunks without a vector, each with only those chunks.</summary>
    public Task<List<Document>> FindWithUnembeddedChunksAsync(CancellationToken cancellationToken) =>
        db.Documents
            .Where(document => document.Chunks.Any(chunk => chunk.Embedding == null))
            .Include(document => document.Chunks.Where(chunk => chunk.Embedding == null))
            // Otherwise the original file is sent once for every chunk.
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    /// <summary>Returns the chunks nearest to the vector, nearest first, as compared by pgvector.</summary>
    public Task<List<SearchResult>> FindNearestChunksAsync(
        float[] vector, int count, CancellationToken cancellationToken)
    {
        var target = new Vector(vector);

        return db.DocumentChunks
            .Where(chunk => chunk.Embedding != null)
            .OrderBy(chunk => chunk.Embedding!.CosineDistance(target))
            .Take(count)
            .Select(AsResult(target))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns the chunks that share words with the query, best first. PostgreSQL reduces Swedish words to
    /// their stems and drops the most common ones, so "upphandlingen" also finds "upphandling".
    /// The vector is only used to report how similar each chunk is.
    /// </summary>
    public async Task<List<SearchResult>> FindByWordsAsync(
        string query, float[] vector, int count, CancellationToken cancellationToken)
    {
        // The word vectors are made on every search. A large collection needs a stored, indexed column.
        var ids = await db.Database.SqlQuery<int>($"""
                WITH chunks AS (
                    SELECT "Id", tsvector_to_array(to_tsvector('swedish', "Content")) AS words
                    FROM "DocumentChunks"
                    WHERE "Embedding" IS NOT NULL),
                weights AS (
                    -- A word found in few chunks says more than a word found in all of them.
                    SELECT term, ln((SELECT count(*) FROM chunks)::float8 / count(*)) AS weight
                    FROM unnest(tsvector_to_array(to_tsvector('swedish', {query}))) AS term
                    JOIN chunks ON term = ANY(words)
                    GROUP BY term)
                SELECT "Id" AS "Value"
                FROM chunks
                JOIN weights ON term = ANY(words)
                GROUP BY "Id"
                HAVING sum(weight) > 0
                ORDER BY sum(weight) DESC, "Id"
                LIMIT {count}
                """)
            .ToListAsync(cancellationToken);

        var found = await db.DocumentChunks
            .Where(chunk => ids.Contains(chunk.Id))
            .Select(AsResult(new Vector(vector)))
            .ToListAsync(cancellationToken);

        return found.OrderBy(result => ids.IndexOf(result.ChunkId)).ToList();
    }

    public void Add(Document document) => db.Documents.Add(document);

    /// <summary>Saves all pending changes in one transaction.</summary>
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    // pgvector gives the cosine distance, which is 1 - similarity.
    private static Expression<Func<DocumentChunk, SearchResult>> AsResult(Vector target) =>
        chunk => new SearchResult(
            chunk.Id,
            chunk.DocumentId,
            chunk.Document.FileName,
            chunk.Document.Title,
            chunk.SourceSection,
            chunk.Content,
            1 - chunk.Embedding!.CosineDistance(target));
}
