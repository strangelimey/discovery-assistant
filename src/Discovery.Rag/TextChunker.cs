namespace Discovery.Rag;

public sealed record ChunkingOptions
{
	/// <summary>
	/// Upper bound per chunk, in characters (~4 chars per token, so 2000
	/// chars is roughly a 500-token chunk - big enough to carry a complete
	/// thought, small enough that retrieval stays precise).
	/// </summary>
	public int MaxChunkChars { get; init; } = 2000;

	/// <summary>
	/// How far each chunk reaches back into the previous one. Overlap exists
	/// so that a fact straddling a chunk boundary appears INTACT in at least
	/// one chunk - without it, boundary facts are unfindable by retrieval.
	/// </summary>
	public int OverlapChars { get; init; } = 200;
}

/// <summary>A chunk-to-be: text plus its exact location in the source. Entity identity is ingestion's job.</summary>
public sealed record TextSlice(int Index, int StartOffset, string Text);

public static class TextChunker
{
	/// <summary>
	/// Splits text into overlapping slices, preferring natural boundaries
	/// (paragraph, then sentence, then word) near the size limit over hard
	/// mid-word cuts. Offsets are faithful: every slice is a verbatim
	/// substring of the input at its stated offset.
	/// </summary>
	public static IReadOnlyList<TextSlice> Chunk(string text, ChunkingOptions? options = null)
	{
		options ??= new ChunkingOptions();
		if (options.OverlapChars < 0 || options.OverlapChars * 2 >= options.MaxChunkChars)
		{
			throw new ArgumentException(
				$"Overlap ({options.OverlapChars}) must be non-negative and well under half of MaxChunkChars ({options.MaxChunkChars}).");
		}

		var slices = new List<TextSlice>();
		if (string.IsNullOrWhiteSpace(text))
		{
			return slices;
		}

		var start = 0;
		var index = 0;

		while (start < text.Length)
		{
			var windowEnd = Math.Min(start + options.MaxChunkChars, text.Length);

			// Only hunt for a natural boundary when we're actually cutting;
			// the final chunk takes the remainder as-is.
			if (windowEnd < text.Length)
			{
				windowEnd = FindBreak(text, searchFrom: start + options.MaxChunkChars / 2, windowEnd);
			}

			var sliceText = text[start..windowEnd];
			if (!string.IsNullOrWhiteSpace(sliceText))
			{
				slices.Add(new TextSlice(index++, start, sliceText));
			}

			if (windowEnd >= text.Length)
			{
				break;
			}

			// Step forward, reaching back by the overlap. Progress is
			// guaranteed because a slice is always longer than the overlap
			// (boundary search never shrinks below half of MaxChunkChars,
			// and overlap is validated to be under half).
			start = windowEnd - options.OverlapChars;
		}

		return slices;
	}

	/// <summary>
	/// Walks backward from the window end looking for the best place to cut:
	/// end of paragraph, else end of sentence, else end of word. Returns the
	/// position AFTER the boundary, or the window end when the region is one
	/// unbroken run (then a hard cut is the only option).
	/// </summary>
	private static int FindBreak(string text, int searchFrom, int windowEnd)
	{
		ReadOnlySpan<char> region = text.AsSpan(searchFrom, windowEnd - searchFrom);

		var paragraph = region.LastIndexOf("\n\n");
		if (paragraph >= 0)
		{
			return searchFrom + paragraph + 2;
		}

		var sentence = region.LastIndexOfAny(['.', '!', '?', '\n']);
		if (sentence >= 0)
		{
			return searchFrom + sentence + 1;
		}

		var word = region.LastIndexOf(' ');
		if (word >= 0)
		{
			return searchFrom + word + 1;
		}

		return windowEnd;
	}
}
