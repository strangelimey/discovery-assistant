using Discovery.Llm;

namespace Discovery.Tests.Fakes;

/// <summary>Deterministic embedder: scriptable vectors, records inputs.</summary>
public sealed class FakeEmbeddingModel(int dimensions = 4) : IEmbeddingModel
{
	public List<IReadOnlyList<string>> Batches { get; } = [];
	public Func<string, float[]> VectorFor { get; set; } = _ => new float[dimensions];

	public int Dimensions => dimensions;

	public Task<EmbeddingResult> EmbedAsync(
		IReadOnlyList<string> inputs, CancellationToken cancellationToken = default)
	{
		Batches.Add(inputs);
		var vectors = inputs.Select(VectorFor).ToArray();
		return Task.FromResult(new EmbeddingResult(vectors, inputs.Sum(i => i.Length / 4), "fake-embed"));
	}
}
