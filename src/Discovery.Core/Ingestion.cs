namespace Discovery.Core;

/// <summary>A chunk paired with its embedding, ready to store. The embedding never appears on the domain Chunk itself.</summary>
public sealed record EmbeddedChunk(Chunk Chunk, float[] Embedding);

/// <summary>Write-side port for ingestion, implemented by the data layer.</summary>
public interface IIngestionStore
{
	Task EnsureMatterAsync(Matter matter, CancellationToken cancellationToken = default);

	/// <summary>Idempotency check: has this source already been ingested into this matter?</summary>
	Task<bool> DocumentExistsAsync(Guid matterId, string sourceRef, CancellationToken cancellationToken = default);

	Task SaveDocumentAsync(Document document, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken = default);
}
