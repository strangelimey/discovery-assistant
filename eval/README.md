# Evaluation assets

This directory is the pinned, committed foundation of the M4 evaluation
harness. Unlike `corpus/` (gitignored, ad-hoc), everything here is version
controlled: **evaluation against a corpus that can drift is not evaluation.**

- `corpus/` — 40 emails from Kenneth Lay's sent-mail folder (January–April
  2000), from the [CMU Enron email dataset](https://www.cs.cmu.edu/~enron/),
  public record of the FERC investigation. Fetched originally via
  `scripts/get-enron-sample.ps1` and frozen here for reproducible scoring.
- `golden-set.json` — 54 evaluation questions: 44 answerable (each with the
  source documents a correct retrieval must find and a reference answer) and
  10 deliberately unanswerable (world-knowledge traps, adjacent-topic traps,
  and one question the corpus itself asks and cannot answer). Refusal on
  these is correct behaviour and is scored.

Changing either file changes what the scores mean — treat edits like schema
migrations, and re-baseline `docs/EVALUATION.md` after any change.
