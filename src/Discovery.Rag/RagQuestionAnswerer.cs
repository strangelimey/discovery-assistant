using System.Text;
using Discovery.Core;
using Discovery.Llm;

namespace Discovery.Rag;

public sealed record RagOptions
{
	public int TopK { get; init; } = 5;
	public int MaxAnswerTokens { get; init; } = 2048;
}

/// <summary>
/// What the model must return: its answer, whether the passages actually
/// support one, and WHICH numbered passages back each claim. Structured
/// output guarantees this parses; M3 guardrails enforce what it must contain.
/// </summary>
public sealed record RagAnswerDto(bool CanAnswer, string Answer, int[] CitedPassages);

/// <summary>
/// The read path of RAG: retrieve the most relevant chunks, present them as
/// the ONLY permitted source of truth, and demand a cited, structured answer.
/// </summary>
public sealed class RagQuestionAnswerer(
	IChunkRetriever retriever,
	IChatModel chatModel,
	RagOptions? options = null) : IQuestionAnswerer
{
	private readonly RagOptions options = options ?? new RagOptions();

	private const string SystemPrompt =
		"You are a legal document review assistant. Answer the reviewer's question using ONLY the " +
		"numbered passages provided - never your general knowledge. Every claim in your answer must " +
		"be supported by at least one passage, and citedPassages must list the numbers of ALL " +
		"passages you relied on. If the passages do not contain enough information to answer, set " +
		"canAnswer to false and briefly say what is missing instead of guessing.";

	public async Task<MatterAnswer> AnswerAsync(
		Guid matterId, string question, CancellationToken cancellationToken = default)
	{
		var retrieved = await retriever.RetrieveAsync(matterId, question, options.TopK, cancellationToken);

		// Nothing to ground an answer in: refuse WITHOUT calling the model.
		// No passages means any answer would be pure invention.
		if (retrieved.Count == 0)
		{
			return new MatterAnswer
			{
				Answered = false,
				Text = "No relevant passages were found in this matter's corpus.",
				Citations = [],
				Retrieved = [],
			};
		}

		var result = await chatModel.CompleteStructuredAsync<RagAnswerDto>(new ChatRequest
		{
			SystemPrompt = SystemPrompt,
			Messages = [ChatMessage.User(BuildPrompt(retrieved, question))],
			MaxTokens = options.MaxAnswerTokens,
		}, cancellationToken);

		var dto = result.Value;
		if (!dto.CanAnswer)
		{
			return new MatterAnswer
			{
				Answered = false,
				Text = dto.Answer,
				Citations = [],
				Retrieved = retrieved,
			};
		}

		// Map cited passage numbers back to the chunks they refer to,
		// dropping anything out of range (models occasionally invent a
		// passage number; an invalid citation must not survive).
		var citations = dto.CitedPassages
			.Where(n => n >= 1 && n <= retrieved.Count)
			.Distinct()
			.Order()
			.Select(n => new AnswerCitation(retrieved[n - 1].Chunk.Id, retrieved[n - 1].DocumentSourceRef))
			.ToList();

		return new MatterAnswer
		{
			Answered = true,
			Text = dto.Answer,
			Citations = citations,
			Retrieved = retrieved,
		};
	}

	private static string BuildPrompt(IReadOnlyList<ScoredChunk> retrieved, string question)
	{
		var prompt = new StringBuilder("Passages from the matter corpus:\n\n");
		for (var i = 0; i < retrieved.Count; i++)
		{
			prompt.AppendLine($"[{i + 1}] (source: {retrieved[i].DocumentSourceRef})");
			prompt.AppendLine(retrieved[i].Chunk.Text);
			prompt.AppendLine();
		}
		prompt.Append("Question: ").Append(question);
		return prompt.ToString();
	}
}
