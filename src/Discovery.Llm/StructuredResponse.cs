namespace Discovery.Llm;

/// <summary>A schema-validated, deserialized answer plus the response envelope it arrived in.</summary>
public sealed record StructuredResponse<T>(T Value, ChatResponse Envelope);

/// <summary>
/// Thrown when the model could not produce output matching the requested type,
/// including after the corrective retry. Carries the raw text so failures are
/// diagnosable (and auditable) rather than swallowed.
/// </summary>
public sealed class StructuredOutputException(string message, string rawText, ChatStopReason stopReason)
	: Exception(message)
{
	public string RawText { get; } = rawText;
	public ChatStopReason StopReason { get; } = stopReason;
}
