namespace Discovery.Llm;

/// <summary>A schema-validated, deserialized answer plus the response envelope it arrived in.</summary>
public sealed record StructuredResponse<T>(T Value, ChatResponse Envelope);

/// <summary>
/// Thrown when a single structured-output attempt did not yield a valid
/// instance of the requested type. Carries the FULL response envelope, so
/// callers (retry policy, instrumentation, audit log) can still see what the
/// model said, why it stopped, and what the attempt cost.
/// </summary>
public sealed class StructuredOutputException(string message, ChatResponse response)
	: Exception(message)
{
	public ChatResponse Response { get; } = response;
}
