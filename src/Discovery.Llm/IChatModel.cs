namespace Discovery.Llm;

/// <summary>
/// The port through which the entire application talks to a chat LLM.
/// One instance is bound to one configured provider+model; swapping vendors
/// (Anthropic ↔ OpenAI) or tiers (frontier ↔ cheap) is a composition-root
/// decision, invisible to callers. Nothing outside Discovery.Llm may
/// reference a provider SDK type.
/// </summary>
public interface IChatModel
{
    Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default);
}
