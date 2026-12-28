using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Pgvector;
using RAG_SSC.Server.Models;

namespace RAG_SSC.Server.Data;

public class KnowledgeDbContext(DbContextOptions<KnowledgeDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Makes the migration run CREATE EXTENSION vector.
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Document>(document =>
        {
            document.HasIndex(d => d.FileName).IsUnique();

            // Removing a document also removes its chunks.
            document.HasMany(d => d.Chunks)
                .WithOne(c => c.Document)
                .HasForeignKey(c => c.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // The model uses float[]; the pgvector type stays in the Data folder.
        // No fixed dimension yet: it depends on which embedding model is chosen.
        modelBuilder.Entity<DocumentChunk>()
            .Property(c => c.Embedding)
            .HasColumnType("vector")
            .HasConversion(
                array => new Vector(array!),
                vector => vector.ToArray(),
                new ValueComparer<float[]>(
                    (a, b) => a!.SequenceEqual(b!),
                    a => a.Aggregate(0, (hash, value) => HashCode.Combine(hash, value)),
                    a => a.ToArray()));
    }
}
