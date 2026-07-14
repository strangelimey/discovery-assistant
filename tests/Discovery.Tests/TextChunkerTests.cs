using System.Text;
using Discovery.Rag;

namespace Discovery.Tests;

public class TextChunkerTests
{
	private static string SampleProse(int paragraphs)
	{
		var builder = new StringBuilder();
		for (var i = 0; i < paragraphs; i++)
		{
			builder.Append($"Paragraph {i} discusses the approval of transaction {i}. ");
			builder.Append("The board reviewed the terms at length. Counsel raised no objection. ");
			builder.Append("A follow-up memo was circulated to all participants.\n\n");
		}
		return builder.ToString();
	}

	[Fact]
	public void Short_text_becomes_a_single_chunk_at_offset_zero()
	{
		var slices = TextChunker.Chunk("A short memo about nothing much.");

		var slice = Assert.Single(slices);
		Assert.Equal(0, slice.Index);
		Assert.Equal(0, slice.StartOffset);
		Assert.Equal("A short memo about nothing much.", slice.Text);
	}

	[Fact]
	public void Empty_and_whitespace_text_produce_no_chunks()
	{
		Assert.Empty(TextChunker.Chunk(""));
		Assert.Empty(TextChunker.Chunk("   \n\n\t  "));
	}

	[Fact]
	public void Offsets_are_faithful_every_chunk_is_a_verbatim_substring()
	{
		var text = SampleProse(40);

		foreach (var slice in TextChunker.Chunk(text))
		{
			Assert.Equal(text.Substring(slice.StartOffset, slice.Text.Length), slice.Text);
		}
	}

	[Fact]
	public void No_chunk_exceeds_the_size_limit()
	{
		var options = new ChunkingOptions { MaxChunkChars = 500, OverlapChars = 100 };

		foreach (var slice in TextChunker.Chunk(SampleProse(40), options))
		{
			Assert.True(slice.Text.Length <= 500, $"chunk {slice.Index} is {slice.Text.Length} chars");
		}
	}

	[Fact]
	public void Consecutive_chunks_overlap_so_no_boundary_fact_is_lost()
	{
		var options = new ChunkingOptions { MaxChunkChars = 500, OverlapChars = 100 };
		var slices = TextChunker.Chunk(SampleProse(40), options);

		Assert.True(slices.Count > 2, "test needs a multi-chunk document");
		for (var i = 1; i < slices.Count; i++)
		{
			var previousEnd = slices[i - 1].StartOffset + slices[i - 1].Text.Length;
			Assert.True(slices[i].StartOffset < previousEnd,
				$"chunk {i} starts at {slices[i].StartOffset}, after previous ended at {previousEnd} - a gap");
		}
	}

	[Fact]
	public void Every_character_of_the_source_lands_in_at_least_one_chunk()
	{
		var options = new ChunkingOptions { MaxChunkChars = 500, OverlapChars = 100 };
		var text = SampleProse(40);
		var slices = TextChunker.Chunk(text, options);

		var covered = new bool[text.Length];
		foreach (var slice in slices)
		{
			for (var i = 0; i < slice.Text.Length; i++)
			{
				covered[slice.StartOffset + i] = true;
			}
		}

		Assert.DoesNotContain(false, covered);
	}

	[Fact]
	public void Cuts_fall_on_natural_boundaries_not_mid_word()
	{
		var options = new ChunkingOptions { MaxChunkChars = 500, OverlapChars = 100 };
		var slices = TextChunker.Chunk(SampleProse(40), options);

		// Every non-final chunk should end at whitespace or punctuation,
		// never mid-word (the prose has boundaries everywhere, so the
		// hard-cut fallback should never fire here).
		foreach (var slice in slices.SkipLast(1))
		{
			var lastChar = slice.Text[^1];
			Assert.True(
				char.IsWhiteSpace(lastChar) || lastChar is '.' or '!' or '?',
				$"chunk {slice.Index} ends mid-word: ...{slice.Text[^20..]}");
		}
	}

	[Fact]
	public void Unbroken_text_still_chunks_via_hard_cuts()
	{
		var text = new string('x', 5_000); // no whitespace anywhere
		var options = new ChunkingOptions { MaxChunkChars = 1000, OverlapChars = 100 };

		var slices = TextChunker.Chunk(text, options);

		Assert.True(slices.Count >= 5);
		Assert.All(slices, s => Assert.True(s.Text.Length <= 1000));
	}

	[Fact]
	public void Rejects_overlap_that_would_prevent_progress()
	{
		var options = new ChunkingOptions { MaxChunkChars = 400, OverlapChars = 200 };

		Assert.Throws<ArgumentException>(() => TextChunker.Chunk("some text", options));
	}
}
