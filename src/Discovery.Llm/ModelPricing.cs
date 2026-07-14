namespace Discovery.Llm;

/// <summary>
/// Price sheet for one configured model, in USD per million tokens.
/// Configuration data, not constants: prices change and vary per model,
/// so they arrive from appsettings alongside the model id they price.
/// </summary>
public sealed record ModelPricing(decimal InputUsdPerMillionTokens, decimal OutputUsdPerMillionTokens)
{
	public decimal CostUsdFor(TokenUsage usage) =>
		(usage.InputTokens * InputUsdPerMillionTokens
			+ usage.OutputTokens * OutputUsdPerMillionTokens) / 1_000_000m;
}
