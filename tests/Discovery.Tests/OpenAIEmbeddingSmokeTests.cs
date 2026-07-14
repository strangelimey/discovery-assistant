using Discovery.Llm;

namespace Discovery.Tests;

public sealed class OpenAIApiFactAttribute : FactAttribute
{
	public OpenAIApiFactAttribute()
	{
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
		{
			Skip = "OPENAI_API_KEY is not set - skipping live embeddings smoke test.";
		}
	}
}

public class OpenAIEmbeddingSmokeTests
{
	/// <summary>
	/// Cosine similarity: the angle between two vectors, ignoring length.
	/// 1.0 = same direction (same meaning), 0 = unrelated. This is the exact
	/// comparison pgvector will run in the database during retrieval.
	/// </summary>
	private static double CosineSimilarity(float[] a, float[] b)
	{
		double dot = 0, magnitudeA = 0, magnitudeB = 0;
		for (var i = 0; i < a.Length; i++)
		{
			dot += a[i] * b[i];
			magnitudeA += a[i] * a[i];
			magnitudeB += b[i] * b[i];
		}
		return dot / (Math.Sqrt(magnitudeA) * Math.Sqrt(magnitudeB));
	}

	[OpenAIApiFact]
	public async Task Similar_meaning_lands_closer_than_different_meaning()
	{
		var model = new OpenAIEmbeddingModel(new HttpClient(), new OpenAIEmbeddingOptions
		{
			ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")!,
		});

		var result = await model.EmbedAsync(
		[
			"The board approved the merger with Dynegy.",         // A
			"Directors signed off on the Dynegy acquisition.",    // B - same meaning, different words
			"The car park needs resurfacing before winter.",      // C - unrelated
		]);

		Assert.Equal(3, result.Vectors.Count);
		Assert.All(result.Vectors, v => Assert.Equal(1536, v.Length));
		Assert.True(result.InputTokens > 0);

		var similarPair = CosineSimilarity(result.Vectors[0], result.Vectors[1]);
		var unrelatedPair = CosineSimilarity(result.Vectors[0], result.Vectors[2]);

		Assert.True(similarPair > unrelatedPair + 0.2,
			$"expected a clear gap: similar={similarPair:F3}, unrelated={unrelatedPair:F3}");
	}
}
