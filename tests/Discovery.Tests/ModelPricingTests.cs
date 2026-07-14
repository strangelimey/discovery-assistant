using Discovery.Llm;

namespace Discovery.Tests;

public class ModelPricingTests
{
	[Fact]
	public void Costs_tokens_at_per_million_rates()
	{
		// $5/MTok in, $25/MTok out (Opus 4.8 sticker prices)
		var pricing = new ModelPricing(5m, 25m);

		var cost = pricing.CostUsdFor(new TokenUsage(InputTokens: 1_000_000, OutputTokens: 200_000));

		Assert.Equal(10m, cost); // 5.00 input + 5.00 output
	}

	[Fact]
	public void Small_calls_cost_fractions_of_a_cent_without_rounding_to_zero()
	{
		var pricing = new ModelPricing(5m, 25m);

		var cost = pricing.CostUsdFor(new TokenUsage(InputTokens: 100, OutputTokens: 50));

		Assert.Equal(0.001750m, cost);
	}
}
