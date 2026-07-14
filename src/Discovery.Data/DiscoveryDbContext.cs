using Microsoft.EntityFrameworkCore;

namespace Discovery.Data;

public sealed class DiscoveryDbContext(DbContextOptions<DiscoveryDbContext> options) : DbContext(options)
{
	/// <summary>
	/// Must equal the embedding model's output width (text-embedding-3-small
	/// at 1536). A vector column only ever holds vectors of exactly this
	/// length; changing embedding models means re-embedding the corpus into
	/// a new column, not flipping config.
	/// </summary>
	public const int EmbeddingDimensions = 1536;

	public DbSet<MatterRow> Matters => Set<MatterRow>();
	public DbSet<DocumentRow> Documents => Set<DocumentRow>();
	public DbSet<ChunkRow> Chunks => Set<ChunkRow>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		// Makes the migration itself run CREATE EXTENSION vector - the
		// schema is self-installing on any fresh Postgres with pgvector
		// available, no manual psql step.
		modelBuilder.HasPostgresExtension("vector");

		modelBuilder.Entity<MatterRow>(matter =>
		{
			matter.HasKey(m => m.Id);
			matter.Property(m => m.Name).HasMaxLength(500);
		});

		modelBuilder.Entity<DocumentRow>(document =>
		{
			document.HasKey(d => d.Id);
			document.HasIndex(d => d.MatterId);
			document.Property(d => d.SourceRef).HasMaxLength(1000);
			document.HasOne<MatterRow>()
				.WithMany()
				.HasForeignKey(d => d.MatterId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<ChunkRow>(chunk =>
		{
			chunk.HasKey(c => c.Id);
			chunk.HasIndex(c => new { c.DocumentId, c.Index }).IsUnique();
			chunk.Property(c => c.Embedding).HasColumnType($"vector({EmbeddingDimensions})");
			chunk.HasOne<DocumentRow>()
				.WithMany()
				.HasForeignKey(c => c.DocumentId)
				.OnDelete(DeleteBehavior.Cascade);

			// HNSW: pgvector's approximate-nearest-neighbour index. Without
			// it every similarity query scans and scores ALL chunks (fine at
			// thousands, hopeless at millions); with it, retrieval walks a
			// graph and stays fast at scale, trading a sliver of recall.
			chunk.HasIndex(c => c.Embedding)
				.HasMethod("hnsw")
				.HasOperators("vector_cosine_ops");
		});
	}
}
