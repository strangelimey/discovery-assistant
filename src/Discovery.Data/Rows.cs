using Discovery.Core;
using Pgvector;

namespace Discovery.Data;

// Persistence model, deliberately separate from the Core domain records:
// rows carry infrastructure concerns (the pgvector Vector type) that must
// not leak into the domain. Conversion happens here, at the edge.

public sealed class MatterRow
{
	public required Guid Id { get; init; }
	public required string Name { get; set; }
	public required DateTimeOffset CreatedAt { get; init; }

	public Matter ToDomain() => new() { Id = Id, Name = Name, CreatedAt = CreatedAt };

	public static MatterRow FromDomain(Matter matter) =>
		new() { Id = matter.Id, Name = matter.Name, CreatedAt = matter.CreatedAt };
}

public sealed class DocumentRow
{
	public required Guid Id { get; init; }
	public required Guid MatterId { get; init; }
	public required string SourceRef { get; set; }
	public required string Content { get; set; }
	public required DateTimeOffset IngestedAt { get; init; }

	public Document ToDomain() => new()
	{
		Id = Id,
		MatterId = MatterId,
		SourceRef = SourceRef,
		Content = Content,
		IngestedAt = IngestedAt,
	};

	public static DocumentRow FromDomain(Document document) => new()
	{
		Id = document.Id,
		MatterId = document.MatterId,
		SourceRef = document.SourceRef,
		Content = document.Content,
		IngestedAt = document.IngestedAt,
	};
}

public sealed class ChunkRow
{
	public required Guid Id { get; init; }
	public required Guid DocumentId { get; init; }
	public required int Index { get; init; }
	public required int StartOffset { get; init; }
	public required string Text { get; set; }

	/// <summary>The chunk's embedding - a point in the model's semantic space, stored as vector(N) in Postgres.</summary>
	public required Vector Embedding { get; set; }

	public Chunk ToDomain() => new()
	{
		Id = Id,
		DocumentId = DocumentId,
		Index = Index,
		StartOffset = StartOffset,
		Text = Text,
	};

	public static ChunkRow FromDomain(Chunk chunk, float[] embedding) => new()
	{
		Id = chunk.Id,
		DocumentId = chunk.DocumentId,
		Index = chunk.Index,
		StartOffset = chunk.StartOffset,
		Text = chunk.Text,
		Embedding = new Vector(embedding),
	};
}
