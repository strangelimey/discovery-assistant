using Discovery.Eval;

namespace Discovery.Eval.Tests;

/// <summary>
/// Fast, always-run checks that the committed golden set is intact:
/// authoring mistakes here would silently corrupt every eval score.
/// </summary>
public class GoldenSetTests
{
	[Fact]
	public void Golden_set_loads_and_meets_the_brief()
	{
		var questions = GoldenSet.LoadDefault();

		Assert.InRange(questions.Count, 40, 60);
		Assert.True(questions.Count(q => !q.Answerable) >= 8,
			"need a meaningful unanswerable set to measure refusal correctness");
		Assert.True(questions.Count(q => q.Answerable) >= 35);
	}

	[Fact]
	public void Every_expected_source_exists_in_the_eval_corpus()
	{
		var corpusDir = Path.Combine(GoldenSet.FindEvalDirectory(), "corpus");
		var available = Directory.GetFiles(corpusDir, "*.txt").Select(Path.GetFileName).ToHashSet();

		foreach (var question in GoldenSet.LoadDefault().Where(q => q.Answerable))
		{
			foreach (var source in question.ExpectedSources)
			{
				Assert.True(available.Contains(source),
					$"{question.Id} expects {source}, which is not in eval/corpus");
			}
		}
	}

	[Fact]
	public void Answerable_questions_carry_reference_answers()
	{
		Assert.All(
			GoldenSet.LoadDefault().Where(q => q.Answerable),
			q => Assert.False(string.IsNullOrWhiteSpace(q.ReferenceAnswer), $"{q.Id} has no reference answer"));
	}
}
