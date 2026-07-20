# Architecture

Discovery Assistant is a citation-grounded LLM question-answering system for legal
document review (eDiscovery). A reviewer loads a corpus of documents into a
**matter**, asks questions in natural language, and gets answers drawn **only**
from that corpus — always cited, refused when the corpus doesn't support an
answer, and with every model interaction audit-logged.

## Modules

```
src/
  Discovery.Api            ASP.NET Core Web API — endpoints, auth, streaming
  Discovery.Core           domain model + interfaces. No infrastructure dependencies.
  Discovery.Llm            provider abstraction (IChatModel, IEmbeddingModel)
                           + Anthropic and OpenAI implementations
  Discovery.Rag            ingestion, chunking, embedding, retrieval, prompt assembly
  Discovery.Agent          tool-calling loop, memory (short-term / long-term / scoped)
  Discovery.Guardrails     schema validation, citation enforcement, PII redaction, refusal
  Discovery.Eval           golden set, scorers, CI-runnable evaluation harness
  Discovery.Data           EF Core, Postgres + pgvector, audit log
  Discovery.Web            Blazor reviewer UI
tests/
  Discovery.Tests          unit + integration tests (includes architecture tests)
  Discovery.Eval.Tests     the evaluation harness — runs in CI, thresholds fail the build
```

## Dependency rule

**`Discovery.Core` depends on nothing. Everything depends inward.**

Allowed references between Discovery modules:

| Module                | May reference                    |
| --------------------- | -------------------------------- |
| `Discovery.Core`      | *(nothing)*                      |
| `Discovery.Llm`       | Core                             |
| `Discovery.Guardrails`| Core, Llm *(added M3: redaction decorates the model ports)* |
| `Discovery.Rag`       | Core, Llm                        |
| `Discovery.Agent`     | Core, Llm                        |
| `Discovery.Data`      | Core                             |
| `Discovery.Eval`      | Core, Llm, Rag                   |
| `Discovery.Api`       | anything in `src/`               |
| `Discovery.Web`       | Core (talks to Api over HTTP)    |

Enforcement is twofold:

1. **Project references** — a module physically cannot compile against an
   assembly it doesn't reference, and references are only declared per this table.
2. **Architecture tests** — `tests/Discovery.Tests/ArchitectureTests.cs` asserts
   each module's actual assembly references are a subset of the allowed set, so
   an accidental new reference fails CI.

Interfaces live in `Core`; implementations live in the outer modules and are
composed in `Api`. If `Agent` needs retrieval, it consumes a `Core` interface
that `Rag` implements — it does not reference `Rag`.

## Data stores

- **Postgres + pgvector** (Docker Compose) — relational state (matters,
  documents, audit log) via EF Core, and vector storage/similarity search for
  retrieval.

## Cross-cutting invariants

These are product requirements, not aspirations — each is covered by tests as
its milestone lands:

- **No answer without a citation** to a retrieved chunk; below-threshold
  retrieval confidence produces a refusal, not a guess.
- **PII redaction** runs before any text is sent to a model provider.
- **Every model call is audit-logged** — prompt, response, token counts, cost,
  latency.
- **Matter isolation** — agent memory and retrieval are scoped per matter and
  never leak across matters.
