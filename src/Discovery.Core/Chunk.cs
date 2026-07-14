namespace Discovery.Core;

/// <summary>
/// A retrievable passage of a document - the unit that gets embedded,
/// searched, quoted in prompts, and cited in answers. Offsets locate it
/// exactly in the source document, so a citation can highlight the very
/// characters an answer relied on.
/// </summary>
public sealed record Chunk
{
	public required Guid Id { get; init; }
	public required Guid DocumentId { get; init; }

	/// <summary>Zero-based position of this chunk within its document.</summary>
	public required int Index { get; init; }

	/// <summary>Character offset of this chunk's first character in Document.Content.</summary>
	public required int StartOffset { get; init; }

	public required string Text { get; init; }
}
