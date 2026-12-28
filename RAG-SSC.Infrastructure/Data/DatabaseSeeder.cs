using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RAG_SSC.Domain;

namespace RAG_SSC.Infrastructure.Data;

internal static class DatabaseSeeder
{
    /// <summary>
    /// Adds one test chunk to an empty database, then reads it back to verify
    /// that both writing and reading work.
    /// </summary>
    public static async Task SeedAsync(KnowledgeDbContext db, ILogger logger)
    {
        if (!await db.DocumentChunks.AnyAsync())
        {
            db.DocumentChunks.Add(new DocumentChunk
            {
                DocumentTitle = "Testdokument",
                SourceSection = "Avsnitt 1",
                Content = "Detta är en testrad som visar att databasen går att skriva till och läsa från."
            });
            await db.SaveChangesAsync();
            logger.LogInformation("Seed: wrote a test chunk.");
        }

        // AsNoTracking forces a real query instead of returning the object still held in memory.
        var chunk = await db.DocumentChunks.AsNoTracking().OrderBy(c => c.Id).FirstAsync();
        var count = await db.DocumentChunks.CountAsync();

        logger.LogInformation(
            "Seed: read chunk {Id} '{Title}' / '{Section}': {Content} (rows: {Count})",
            chunk.Id, chunk.DocumentTitle, chunk.SourceSection, chunk.Content, count);
    }
}
