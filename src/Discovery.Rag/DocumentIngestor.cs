using Discovery.Core;
using Discovery.Llm;

namespace Discovery.Rag;

public sealed record IngestionResult(Document? Document, int ChunkCount, bool Skipped);

/// <summary>
/// The write path of RAG: chunk the document, embed the chunks (batched -
/// ingestion is where embedding volume lives), store text + vectors together.
/// Idempotent per (matter, sourceRef): re-running an ingest never re-embeds
/// what is already stored - embeddings cost money.
/// </summary>
public sealed class DocumentIngestor(IEmbeddingModel embeddingModel, IIngestionStore store)
{
	private const int EmbeddingBatchSize = 128;

	public async Task<IngestionResult> IngestAsync(
		Guid matterId,
		string sourceRef,
		string content,
		ChunkingOptions? chunkingOptions = null,
		CancellationToken cancellationToken = default)
	{
		if (await store.DocumentExistsAsync(matterId, sourceRef, cancellationToken))
		{
			return new IngestionResult(Document: null, ChunkCount: 0, Skipped: true);
		}

		var document = new Document
		{
			Id = Guid.NewGuid(),
			MatterId = matterId,
			SourceRef = sourceRef,
			Content = content,
			IngestedAt = DateTimeOffset.UtcNow,
		};

		var slices = TextChunker.Chunk(content, chunkingOptions);
		var embeddedChunks = new List<EmbeddedChunk>(slices.Count);

		foreach (var batch in slices.Chunk(EmbeddingBatchSize))
		{
			var embedded = await embeddingModel.EmbedAsync(
				batch.Select(s => s.Text).ToArray(), cancellationToken);

			foreach (var (slice, vector) in batch.Zip(embedded.Vectors))
			{
				embeddedChunks.Add(new EmbeddedChunk(
					new Chunk
					{
						Id = Guid.NewGuid(),
						DocumentId = document.Id,
						Index = slice.Index,
						StartOffset = slice.StartOffset,
						Text = slice.Text,
					},
					vector));
			}
		}

		await store.SaveDocumentAsync(document, embeddedChunks, cancellationToken);
		return new IngestionResult(document, embeddedChunks.Count, Skipped: false);
	}
}
