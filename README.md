# Discovery Assistant

An LLM-powered assistant for legal document review (eDiscovery), built to
production standards in .NET: a reviewer loads a corpus into a **matter**, asks
questions in natural language, and gets answers drawn **only** from that corpus
— always with citations to source documents, refused outright when the corpus
doesn't support an answer, and with every model interaction audit-logged.

The interesting part isn't calling the model — it's the engineering around it:

- **An evaluation harness that runs in CI.** A golden set of question →
  expected-source pairs, scored for retrieval precision/recall, groundedness,
  and refusal correctness. A prompt change that regresses groundedness fails
  the build.
- **Guardrails as tested invariants.** No answer without a citation. Structured
  output validated on the way out. PII redacted before anything reaches a
  provider. Refusal when retrieval confidence is low.
- **Observability.** Token cost, dollars, and latency per request; a full audit
  log of every prompt and response.
- **Model-agnostic architecture.** Anthropic primary, OpenAI behind the same
  abstraction.

## Stack

.NET 10 · ASP.NET Core Web API · Blazor · Postgres + pgvector · EF Core ·
xUnit · Serilog · Docker Compose · GitHub Actions

## Getting started

```bash
docker compose up -d    # Postgres + pgvector
dotnet test             # build + all tests (architecture tests included)
dotnet run --project src/Discovery.Api
```

## Status

| Milestone | Scope | Status |
| --- | --- | --- |
| M0 | Solution skeleton, Docker Compose, CI, architecture docs | ✅ |
| M1 | LLM provider abstraction — streaming, structured output, cost instrumentation | ✅ |
| M2 | Ingestion + RAG pipeline with citation-grounded answers | ✅ |
| M3 | Guardrails — mandatory citations, schema validation, PII redaction, refusal | ✅ |
| M4 | Evaluation harness in CI with build-failing thresholds | ✅ |
| M5 | Agent tool-calling + memory (short-term / long-term / matter-scoped) | — |
| M6 | Blazor reviewer UI + audit log view | — |
| M7 | Write-up: where LLMs quietly fail | — |

Architecture and dependency rules: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
Evaluation methodology, current scores, and honest failure analysis:
[docs/EVALUATION.md](docs/EVALUATION.md) — headline baseline: retrieval
recall@5 0.977, refusal correctness 1.000, groundedness 0.953, with
build-failing thresholds under each.

The corpus is public-domain material only (e.g. the Enron email dataset).
Nothing real or sensitive is stored in this repository or its database.
