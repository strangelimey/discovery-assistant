namespace Discovery.Core;

/// <summary>One claim-supporting reference from an answer back to a specific stored chunk.</summary>
public sealed record AnswerCitation(Guid ChunkId, string DocumentSourceRef);

/// <summary>
/// The outcome of asking a matter a question. Answered=false is a first-class
/// result, not an error: "the corpus doesn't say" is the correct answer to
/// many questions, and M3 makes refusing the DEFAULT whenever support is weak.
/// </summary>
public sealed record MatterAnswer
{
	public required bool Answered { get; init; }
	public required string Text { get; init; }
	public required IReadOnlyList<AnswerCitation> Citations { get; init; }

	/// <summary>What retrieval surfaced (whether cited or not) - for the audit log and the eval harness.</summary>
	public required IReadOnlyList<ScoredChunk> Retrieved { get; init; }
}

/// <summary>
/// Question in, cited answer out. The port the API serves, the M3 guardrails
/// decorate, and the M4 eval harness measures.
/// </summary>
public interface IQuestionAnswerer
{
	Task<MatterAnswer> AnswerAsync(Guid matterId, string question, CancellationToken cancellationToken = default);
}
