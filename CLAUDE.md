# Discovery Assistant — agent context

Citation-grounded LLM question-answering over legal document corpora
(eDiscovery). .NET 10 / C#, ASP.NET Core Web API + Blazor, Postgres + pgvector,
Anthropic primary / OpenAI secondary behind one abstraction.

## Commands

```bash
dotnet build                 # warnings are errors
dotnet test                  # includes architecture tests + (from M4) the eval harness
docker compose up -d         # Postgres + pgvector on localhost:5432
```

## Rules

- **Dependency rule:** `Discovery.Core` depends on nothing; everything depends
  inward. The allowed-reference table lives in `docs/ARCHITECTURE.md` and is
  enforced by `tests/Discovery.Tests/ArchitectureTests.cs`. When adding a
  project reference, update table and test together — never weaken the test to
  make a reference compile.
- Interfaces go in `Core`; implementations in outer modules; composition in `Api`.
- Every guardrail is a tested invariant: no uncited answers, PII redaction
  before provider calls, per-matter memory isolation, full audit logging of
  every model call. Do not add a model-calling path that bypasses them.
- **Cost discipline:** cheapest capable model for embeddings and eval; frontier
  model only on the interactive path. Never re-embed an unchanged chunk. Token
  cost and latency are captured per call from M1 onward.
- Corpus is public-domain only (e.g. Enron emails, CourtListener opinions).
  Nothing real or sensitive goes in the repo or the database.
- TDD where behaviour is deterministic; the eval harness (M4) covers the
  non-deterministic parts with build-failing thresholds.

## Milestones

M0 skeleton ✅ · M1 LLM integration ✅ · M2 ingestion + RAG ✅ ·
M3 guardrails ✅ · M4 evaluation harness ✅ (baselines in docs/EVALUATION.md;
full eval needs RUN_FULL_EVAL=1, ~$1.20/run) · M5 agent tools + memory ·
M6 reviewer UI + audit view · M7 write-up and publish.

Each milestone ends working, committed, and described in the README. Don't
build ahead of the current milestone.
