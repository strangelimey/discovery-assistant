namespace Discovery.Core;

/// <summary>
/// One source document in a matter's corpus - an email, a memo, an opinion.
/// Content is the full extracted text; the original file itself is not our
/// concern (a real pipeline would keep a pointer to blob storage).
/// </summary>
public sealed record Document
{
	public required Guid Id { get; init; }
	public required Guid MatterId { get; init; }

	/// <summary>Where this came from - filename, message id, docket ref. Shown in citations.</summary>
	public required string SourceRef { get; init; }

	public required string Content { get; init; }
	public DateTimeOffset IngestedAt { get; init; }
}
