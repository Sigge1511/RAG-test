using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Pgvector;
using RAG_SSC.Domain;

namespace RAG_SSC.Infrastructure.Data;

public class KnowledgeDbContext(DbContextOptions<KnowledgeDbContext> options) : DbContext(options)
{
    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Makes the migration run CREATE EXTENSION vector.
        modelBuilder.HasPostgresExtension("vector");

        // The domain uses float[]; the pgvector type stays in this layer.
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
