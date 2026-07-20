namespace Discovery.Guardrails;

public sealed record GuardrailOptions
{
	/// <summary>
	/// Minimum cosine similarity for a retrieved chunk to count as evidence.
	/// Below this, a chunk is noise that happened to be nearest - answering
	/// from it would be guessing with citations attached. The default is a
	/// starting point; M4's eval harness exists to tune it empirically.
	/// </summary>
	public double MinSimilarity { get; init; } = 0.25;
}
