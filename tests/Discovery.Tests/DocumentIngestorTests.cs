using Discovery.Core;
using Discovery.Rag;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class DocumentIngestorTests
{
	private sealed class FakeIngestionStore : IIngestionStore
	{
		public HashSet<(Guid MatterId, string SourceRef)> Existing { get; } = [];
		public List<(Document Document, IReadOnlyList<EmbeddedChunk> Chunks)> Saved { get; } = [];

		public Task EnsureMatterAsync(Matter matter, CancellationToken cancellationToken = default) =>
			Task.CompletedTask;

		public Task<bool> DocumentExistsAsync(Guid matterId, string sourceRef, CancellationToken cancellationToken = default) =>
			Task.FromResult(Existing.Contains((matterId, sourceRef)));

		public Task SaveDocumentAsync(Document document, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken = default)
		{
			Saved.Add((document, chunks));
			return Task.CompletedTask;
		}
	}

	[Fact]
	public async Task Chunks_embeds_and_stores_a_document()
	{
		var embedder = new FakeEmbeddingModel(dimensions: 4) { VectorFor = text => [text.Length, 0, 0, 0] };
		var store = new FakeIngestionStore();
		var ingestor = new DocumentIngestor(embedder, store);
		var matterId = Guid.NewGuid();

		var result = await ingestor.IngestAsync(matterId, "memo.txt", "A short memo about the deal.");

		Assert.False(result.Skipped);
		Assert.Equal(1, result.ChunkCount);

		var (document, chunks) = Assert.Single(store.Saved);
		Assert.Equal(matterId, document.MatterId);
		Assert.Equal("memo.txt", document.SourceRef);

		var embedded = Assert.Single(chunks);
		Assert.Equal(document.Id, embedded.Chunk.DocumentId);
		Assert.Equal("A short memo about the deal.", embedded.Chunk.Text);
		Assert.Equal(embedded.Chunk.Text.Length, embedded.Embedding[0]); // the fake's fingerprint: right text -> right vector
	}

	[Fact]
	public async Task Skips_documents_already_ingested_without_embedding_anything()
	{
		var embedder = new FakeEmbeddingModel();
		var store = new FakeIngestionStore();
		var matterId = Guid.NewGuid();
		store.Existing.Add((matterId, "memo.txt"));

		var ingestor = new DocumentIngestor(embedder, store);
		var result = await ingestor.IngestAsync(matterId, "memo.txt", "content");

		Assert.True(result.Skipped);
		Assert.Empty(embedder.Batches); // no embedding spend on a re-run
		Assert.Empty(store.Saved);
	}

	[Fact]
	public async Task Embeds_in_batches_not_one_call_per_chunk()
	{
		var embedder = new FakeEmbeddingModel();
		var store = new FakeIngestionStore();
		var ingestor = new DocumentIngestor(embedder, store);

		// ~300 small chunks via aggressive chunking options.
		var text = string.Join("\n\n", Enumerable.Range(0, 300).Select(i => $"Paragraph {i} says something distinct."));
		var options = new ChunkingOptions { MaxChunkChars = 120, OverlapChars = 20 };

		var result = await ingestor.IngestAsync(Guid.NewGuid(), "big.txt", text, options);

		Assert.True(result.ChunkCount > 128, $"expected more chunks than one batch holds, got {result.ChunkCount}");
		Assert.True(embedder.Batches.Count <= 4,
			$"expected few large batches, got {embedder.Batches.Count} calls");
		Assert.All(embedder.Batches, b => Assert.True(b.Count <= 128));
	}
}
