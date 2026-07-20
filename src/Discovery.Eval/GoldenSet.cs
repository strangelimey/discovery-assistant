using System.Text.Json;

namespace Discovery.Eval;

/// <summary>
/// One evaluation case. Answerable questions carry the source documents a
/// correct retrieval must find and a reference answer for human review.
/// Unanswerable questions are deliberate: a system that never refuses would
/// score perfectly on answerable cases and be dangerous in production.
/// </summary>
public sealed record GoldenQuestion(
	string Id,
	string Question,
	bool Answerable,
	IReadOnlyList<string> ExpectedSources,
	string? ReferenceAnswer = null,
	string? Notes = null);

public static class GoldenSet
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	private sealed record GoldenSetFile(List<GoldenQuestion> Questions);

	public static IReadOnlyList<GoldenQuestion> Load(string path)
	{
		var file = JsonSerializer.Deserialize<GoldenSetFile>(File.ReadAllText(path), JsonOptions)
			?? throw new InvalidDataException($"Golden set at {path} is empty.");

		Validate(file.Questions, path);
		return file.Questions;
	}

	/// <summary>Locates eval/golden-set.json by walking up from the test binary to the repo root.</summary>
	public static IReadOnlyList<GoldenQuestion> LoadDefault() =>
		Load(Path.Combine(FindEvalDirectory(), "golden-set.json"));

	public static string FindEvalDirectory()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			var candidate = Path.Combine(directory.FullName, "eval");
			if (Directory.Exists(candidate))
			{
				return candidate;
			}
			directory = directory.Parent;
		}
		throw new DirectoryNotFoundException(
			"Could not locate the eval/ directory above " + AppContext.BaseDirectory);
	}

	private static void Validate(List<GoldenQuestion> questions, string path)
	{
		var errors = new List<string>();

		var duplicateIds = questions.GroupBy(q => q.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
		if (duplicateIds.Count > 0)
		{
			errors.Add($"duplicate ids: {string.Join(", ", duplicateIds)}");
		}

		foreach (var question in questions)
		{
			if (string.IsNullOrWhiteSpace(question.Question))
			{
				errors.Add($"{question.Id}: empty question");
			}
			if (question.Answerable && question.ExpectedSources.Count == 0)
			{
				errors.Add($"{question.Id}: answerable but no expected sources");
			}
			if (!question.Answerable && question.ExpectedSources.Count > 0)
			{
				errors.Add($"{question.Id}: unanswerable but has expected sources");
			}
		}

		if (errors.Count > 0)
		{
			throw new InvalidDataException(
				$"Golden set at {path} failed validation:\n - " + string.Join("\n - ", errors));
		}
	}
}
