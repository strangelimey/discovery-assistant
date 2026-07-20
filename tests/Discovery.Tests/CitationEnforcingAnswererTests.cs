using Discovery.Core;
using Discovery.Guardrails;
using Discovery.Llm;
using Discovery.Rag;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class CitationEnforcingAnswererTests
{
	private sealed class FakeAnswerer(MatterAnswer answer) : IQuestionAnswerer
	{
		public Task<MatterAnswer> AnswerAsync(
			Guid matterId, string question, CancellationToken cancellationToken = default) =>
			Task.FromResult(answer);
	}

	private static ScoredChunk Scored(string text) => new(
		new Chunk
		{
			Id = Guid.NewGuid(),
			DocumentId = Guid.NewGuid(),
			Index = 0,
			StartOffset = 0,
			Text = text,
		},
		"doc.txt",
		0.7);

	[Fact]
	public async Task Uncited_answer_is_withheld_and_becomes_a_refusal()
	{
		var retrieved = new[] { Scored("some context") };
		var uncited = new MatterAnswer
		{
			Answered = true,
			Text = "A confident answer with no supporting citations.",
			Citations = [],
			Retrieved = retrieved,
		};
		var guarded = new CitationEnforcingAnswerer(new FakeAnswerer(uncited));

		var result = await guarded.AnswerAsync(Guid.NewGuid(), "question");

		Assert.False(result.Answered);
		Assert.DoesNotContain("confident answer", result.Text); // the uncited text must not leak
		Assert.Contains("withheld", result.Text);
		Assert.Equal(retrieved, result.Retrieved); // audit trail preserved
	}

	[Fact]
	public async Task Cited_answer_passes_through_untouched()
	{
		var cited = new MatterAnswer
		{
			Answered = true,
			Text = "Rebecca Marsh approved it.",
			Citations = [new AnswerCitation(Guid.NewGuid(), "minutes.txt")],
			Retrieved = [Scored("evidence")],
		};
		var guarded = new CitationEnforcingAnswerer(new FakeAnswerer(cited));

		var result = await guarded.AnswerAsync(Guid.NewGuid(), "question");

		Assert.Same(cited, result);
	}

	[Fact]
	public async Task Refusals_pass_through_untouched()
	{
		var refusal = new MatterAnswer
		{
			Answered = false,
			Text = "The passages do not contain this information.",
			Citations = [],
			Retrieved = [],
		};
		var guarded = new CitationEnforcingAnswerer(new FakeAnswerer(refusal));

		var result = await guarded.AnswerAsync(Guid.NewGuid(), "question");

		Assert.Same(refusal, result);
	}

	[Fact]
	public async Task End_to_end_a_model_citing_only_invalid_passages_is_refused()
	{
		// The real gap this guardrail closes: RagQuestionAnswerer drops the
		// invalid citation [9], leaving an answered-but-uncited result.
		var retriever = new FakeRetrieverWithOneChunk();
		var chatModel = new FakeChatModel();
		chatModel.OnStructured.Enqueue(_ => new StructuredResponse<RagAnswerDto>(
			new RagAnswerDto(CanAnswer: true, "Fabricated but confident.", CitedPassages: [9]),
			FakeChatModel.Canned("{}")));

		var guarded = new CitationEnforcingAnswerer(new RagQuestionAnswerer(retriever, chatModel));
		var result = await guarded.AnswerAsync(Guid.NewGuid(), "question");

		Assert.False(result.Answered);
		Assert.DoesNotContain("Fabricated", result.Text);
		Assert.Single(result.Retrieved);
	}

	private sealed class FakeRetrieverWithOneChunk : IChunkRetriever
	{
		public Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
			Guid matterId, string question, int topK, CancellationToken cancellationToken = default) =>
			Task.FromResult<IReadOnlyList<ScoredChunk>>([Scored("real passage")]);
	}
}
