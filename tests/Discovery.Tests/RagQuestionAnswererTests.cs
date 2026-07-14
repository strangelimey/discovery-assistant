using Discovery.Core;
using Discovery.Llm;
using Discovery.Rag;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class RagQuestionAnswererTests
{
	private sealed class FakeChunkRetriever : IChunkRetriever
	{
		public IReadOnlyList<ScoredChunk> Results { get; set; } = [];
		public string? LastQuestion { get; private set; }

		public Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
			Guid matterId, string question, int topK, CancellationToken cancellationToken = default)
		{
			LastQuestion = question;
			return Task.FromResult(Results);
		}
	}

	private static ScoredChunk Scored(string text, string sourceRef, double similarity) => new(
		new Chunk
		{
			Id = Guid.NewGuid(),
			DocumentId = Guid.NewGuid(),
			Index = 0,
			StartOffset = 0,
			Text = text,
		},
		sourceRef,
		similarity);

	[Fact]
	public async Task Empty_retrieval_refuses_without_calling_the_model()
	{
		var retriever = new FakeChunkRetriever();
		var chatModel = new FakeChatModel(); // empty OnStructured queue: any call would throw
		var answerer = new RagQuestionAnswerer(retriever, chatModel);

		var answer = await answerer.AnswerAsync(Guid.NewGuid(), "who approved it?");

		Assert.False(answer.Answered);
		Assert.Empty(answer.Citations);
		Assert.Empty(chatModel.Requests);
	}

	[Fact]
	public async Task Builds_a_numbered_passage_prompt_and_maps_citations_back_to_chunks()
	{
		var retriever = new FakeChunkRetriever
		{
			Results =
			[
				Scored("Rebecca Marsh approved the pipeline deal.", "board-minutes.txt", 0.91),
				Scored("The deal closed in October.", "closing-memo.txt", 0.84),
			],
		};
		var chatModel = new FakeChatModel();
		chatModel.OnStructured.Enqueue(_ => new StructuredResponse<RagAnswerDto>(
			new RagAnswerDto(CanAnswer: true, "Rebecca Marsh approved it.", CitedPassages: [1, 1, 7]),
			FakeChatModel.Canned("{}")));

		var answerer = new RagQuestionAnswerer(retriever, chatModel);
		var answer = await answerer.AnswerAsync(Guid.NewGuid(), "Who approved the pipeline deal?");

		// The prompt: numbered passages with sources, then the question.
		var request = Assert.Single(chatModel.Requests);
		var prompt = Assert.Single(request.Messages).Content;
		Assert.Contains("[1] (source: board-minutes.txt)", prompt);
		Assert.Contains("Rebecca Marsh approved the pipeline deal.", prompt);
		Assert.Contains("[2] (source: closing-memo.txt)", prompt);
		Assert.Contains("Question: Who approved the pipeline deal?", prompt);
		Assert.Contains("ONLY", request.SystemPrompt);

		// Citations: duplicates collapsed, invented passage 7 dropped.
		Assert.True(answer.Answered);
		var citation = Assert.Single(answer.Citations);
		Assert.Equal(retriever.Results[0].Chunk.Id, citation.ChunkId);
		Assert.Equal("board-minutes.txt", citation.DocumentSourceRef);
		Assert.Equal(2, answer.Retrieved.Count);
	}

	[Fact]
	public async Task Model_declining_yields_an_unanswered_result()
	{
		var retriever = new FakeChunkRetriever
		{
			Results = [Scored("Something unrelated.", "misc.txt", 0.35)],
		};
		var chatModel = new FakeChatModel();
		chatModel.OnStructured.Enqueue(_ => new StructuredResponse<RagAnswerDto>(
			new RagAnswerDto(CanAnswer: false, "The passages do not identify who approved the deal.", []),
			FakeChatModel.Canned("{}")));

		var answerer = new RagQuestionAnswerer(retriever, chatModel);
		var answer = await answerer.AnswerAsync(Guid.NewGuid(), "Who approved it?");

		Assert.False(answer.Answered);
		Assert.Contains("do not identify", answer.Text);
		Assert.Empty(answer.Citations);
		Assert.Single(answer.Retrieved); // still recorded for audit/eval
	}
}
