using Discovery.Core;
using Microsoft.EntityFrameworkCore;

namespace Discovery.Data;

public sealed class EfIngestionStore(DiscoveryDbContext db) : IIngestionStore
{
	public async Task EnsureMatterAsync(Matter matter, CancellationToken cancellationToken = default)
	{
		if (!await db.Matters.AnyAsync(m => m.Id == matter.Id, cancellationToken))
		{
			db.Matters.Add(MatterRow.FromDomain(matter));
			await db.SaveChangesAsync(cancellationToken);
		}
	}

	public Task<bool> DocumentExistsAsync(
		Guid matterId, string sourceRef, CancellationToken cancellationToken = default) =>
		db.Documents.AnyAsync(
			d => d.MatterId == matterId && d.SourceRef == sourceRef, cancellationToken);

	public async Task SaveDocumentAsync(
		Document document, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken = default)
	{
		db.Documents.Add(DocumentRow.FromDomain(document));
		db.Chunks.AddRange(chunks.Select(c => ChunkRow.FromDomain(c.Chunk, c.Embedding)));
		await db.SaveChangesAsync(cancellationToken);
	}
}
