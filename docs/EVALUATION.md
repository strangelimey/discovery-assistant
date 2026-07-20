# Evaluation

The evaluation harness is the answer to the question every LLM system should
be forced to answer: **how would you know if it quietly got worse?** It runs
as `dotnet test`, and its thresholds fail the build.

## What is measured

| Metric | Question it answers | Computed over |
|---|---|---|
| Retrieval recall@5 | Did search surface the documents the answer needs? | 44 answerable golden questions, document level |
| Retrieval precision@5 | How much of what surfaced was relevant? | same |
| Refusal correctness | Are unanswerable questions refused? | 10 deliberately unanswerable questions |
| False refusal rate | Are answerable questions wrongly refused? | 44 answerable questions |
| Groundedness | Is every claim in an answer supported by the retrieved passages? | every answered question, LLM-as-judge (Haiku) |

The golden set (`eval/golden-set.json`, 54 questions over a pinned 40-email
Enron corpus) includes three kinds of unanswerable question: world-knowledge
traps (the Raptor SPEs — the model knows them thoroughly; the corpus never
mentions them), adjacent-topic traps (the corpus states the MS150 fundraising
*goal* but never the outcome), and one meta case (an email in the corpus asks
when the OECD Forum is, and no email answers it).

Retrieval is measured on the **raw** retriever (search quality, no refusal
policy in the reading); answering is measured on the **full production
pipeline** — similarity floor, citation enforcement, PII redaction included.

## Current scores (baseline, July 2026)

| Metric | Score | Build-failing threshold |
|---|---|---|
| Retrieval recall@5 | **0.977** | ≥ 0.85 |
| Retrieval full-recall rate | **0.977** | ≥ 0.80 |
| Retrieval precision@5 | **0.325** | ≥ 0.30 |
| Refusal correctness | **1.000** | ≥ 0.80 |
| False refusal rate | **0.023** | ≤ 0.10 |
| Groundedness | **0.953** | ≥ 0.85 |

Thresholds are a ratchet, set under the measured baseline with headroom for
run-to-run noise (each unanswerable question is worth 0.1 of refusal
correctness; the judge itself is noisy — see below). Precision@5 is low by
design: five documents are retrieved even for single-source questions, and
the groundedness score confirms the model ignores the padding.

Cost per full run: ≈ $1.20 (54 frontier-model answers + 54 cheap judge
calls). Retrieval-only eval costs ≈ $0.001 and runs freely.

## Failure cases, and what they taught

**a24 — the one retrieval miss, and its cascade.** "What was Ken Lay's new
email address expected to be?" expects `14.txt` (his assistant discussing the
new address format). Retrieval instead surfaced `30.txt` — an email literally
titled "This is a test to confirm we have the correct email address for Mr.
Ken Lay". Semantically, the embedding made a defensible choice; the golden-set
author underestimated a rival document. Downstream, the system then refused —
correctly, given what it was shown — which is also the entire false-refusal
rate (1/44). Lesson: retrieval failures cascade, but a well-guarded pipeline
degrades to a safe refusal rather than a confident wrong answer.

**a27 / a32 — the judge is a measurement instrument with its own error bars.**
Both "ungrounded" flags are false positives: the flagged claims are nearly
verbatim from the retrieved passages (e.g. "Mr. Lay will be on this
conference call at 3:30" judged unsupported against a passage saying exactly
that). The cheap judge model is over-strict with paraphrase and pronoun
disambiguation. Groundedness is therefore treated as a *change detector* —
reliable for spotting regressions against a stable baseline — not as absolute
truth. True groundedness is likely higher than measured.

## Running it

```bash
# cheap: retrieval metrics only (needs OPENAI_API_KEY + Postgres)
dotnet test tests/Discovery.Eval.Tests

# full: answers + judge (~$1.20). Explicit opt-in required.
RUN_FULL_EVAL=1 dotnet test tests/Discovery.Eval.Tests
```

In CI, the cheap tier runs on every push; the full eval runs on pull requests
and manual dispatch only.

The eval corpus and golden set are pinned and committed (`eval/`): scores are
only comparable across time if the thing being measured holds still. Editing
either invalidates the baseline — re-run and update this document.
