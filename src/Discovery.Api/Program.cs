using Anthropic;
using Discovery.Api;
using Discovery.Core;
using Discovery.Data;
using Discovery.Guardrails;
using Discovery.Llm;
using Discovery.Rag;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog: structured logs to the console. The InstrumentedChatModel's
// per-call cost/latency lines flow through this sink.
builder.Host.UseSerilog((context, config) => config
	.MinimumLevel.Information()
	.MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
	.WriteTo.Console());

builder.Services.AddOpenApi();

// --- Persistence ---
var connectionString = builder.Configuration.GetConnectionString("Discovery")
	?? throw new InvalidOperationException("ConnectionStrings:Discovery is not configured.");
builder.Services.AddDbContext<DiscoveryDbContext>(options =>
	options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));

// --- LLM stack ---
// API keys come from environment variables ONLY (ANTHROPIC_API_KEY is read
// by the SDK itself; OPENAI_API_KEY is read here). Never from appsettings.
builder.Services.AddSingleton(new AnthropicClient());
builder.Services.AddSingleton<IChatModel>(sp =>
{
	var llm = builder.Configuration.GetSection("Llm");
	var pricing = new ModelPricing(
		llm.GetValue<decimal>("ChatInputUsdPerMillionTokens"),
		llm.GetValue<decimal>("ChatOutputUsdPerMillionTokens"));

	// Composition order matters: retry OUTSIDE instrumentation (each attempt
	// costed individually); redaction INNERMOST (nothing reaches the provider
	// adapter unredacted, retry echoes included).
	return new StructuredRetryChatModel(
		new InstrumentedChatModel(
			new RedactingChatModel(
				new AnthropicChatModel(
					sp.GetRequiredService<AnthropicClient>(),
					llm.GetValue<string>("ChatModel") ?? "claude-opus-4-8"),
				sp.GetRequiredService<PiiRedactor>()),
			pricing,
			sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<InstrumentedChatModel>>()));
});

builder.Services.AddHttpClient(nameof(OpenAIEmbeddingModel));
builder.Services.AddSingleton<IEmbeddingModel>(sp =>
{
	var llm = builder.Configuration.GetSection("Llm");
	var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
		?? throw new InvalidOperationException("OPENAI_API_KEY environment variable is not set.");
	var httpClient = sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(OpenAIEmbeddingModel));
	return new RedactingEmbeddingModel(
		new OpenAIEmbeddingModel(httpClient, new OpenAIEmbeddingOptions
		{
			ApiKey = apiKey,
			Model = llm.GetValue<string>("EmbeddingModel") ?? "text-embedding-3-small",
			Dimensions = llm.GetValue<int?>("EmbeddingDimensions") ?? DiscoveryDbContext.EmbeddingDimensions,
		}),
		sp.GetRequiredService<PiiRedactor>());
});

// --- Guardrails ---
builder.Services.AddSingleton(new GuardrailOptions
{
	MinSimilarity = builder.Configuration.GetValue<double?>("Guardrails:MinSimilarity") ?? 0.25,
});
builder.Services.AddSingleton(new PiiRedactor(new PiiRedactionOptions
{
	RedactPhone = builder.Configuration.GetValue<bool?>("Guardrails:Pii:RedactPhone") ?? false,
	RedactEmail = builder.Configuration.GetValue<bool?>("Guardrails:Pii:RedactEmail") ?? false,
}));

// --- RAG pipeline ---
builder.Services.AddScoped<IIngestionStore, EfIngestionStore>();
builder.Services.AddScoped<ISimilaritySearch, PgVectorSimilaritySearch>();
// Retrieval is wrapped in the similarity-floor guardrail: weak evidence is
// discarded here, so off-corpus questions refuse before any model spend.
builder.Services.AddScoped<IChunkRetriever>(sp => new SimilarityFloorRetriever(
	new ChunkRetriever(
		sp.GetRequiredService<IEmbeddingModel>(),
		sp.GetRequiredService<ISimilaritySearch>()),
	sp.GetRequiredService<GuardrailOptions>()));
builder.Services.AddScoped<DocumentIngestor>();
// Answering wrapped in the no-citation-no-answer guardrail: an answered
// result with zero valid citations is withheld and served as a refusal.
builder.Services.AddScoped<IQuestionAnswerer>(sp => new CitationEnforcingAnswerer(
	new RagQuestionAnswerer(
		sp.GetRequiredService<IChunkRetriever>(),
		sp.GetRequiredService<IChatModel>())));

var app = builder.Build();

// Schema is self-installing: pending migrations apply at startup. The type
// catalogue is then reloaded - it was cached at connection open, BEFORE the
// migration's CREATE EXTENSION vector ran, and the stale cache would fail
// every vector write on a fresh database.
using (var scope = app.Services.CreateScope())
{
	var db = scope.ServiceProvider.GetRequiredService<DiscoveryDbContext>();
	db.Database.Migrate();
	var connection = (Npgsql.NpgsqlConnection)db.Database.GetDbConnection();
	connection.Open();
	connection.ReloadTypes();
}

if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/matters", async (CreateMatterRequest request, IIngestionStore store) =>
{
	if (string.IsNullOrWhiteSpace(request.Name))
	{
		return Results.BadRequest(new { error = "Name is required." });
	}

	var matter = new Matter
	{
		Id = Guid.NewGuid(),
		Name = request.Name.Trim(),
		CreatedAt = DateTimeOffset.UtcNow,
	};
	await store.EnsureMatterAsync(matter);
	return Results.Created($"/matters/{matter.Id}", matter);
});

app.MapPost("/matters/{matterId:guid}/documents",
	async (Guid matterId, IngestDocumentRequest request, DocumentIngestor ingestor, DiscoveryDbContext db) =>
	{
		if (string.IsNullOrWhiteSpace(request.SourceRef) || string.IsNullOrWhiteSpace(request.Content))
		{
			return Results.BadRequest(new { error = "SourceRef and Content are required." });
		}
		if (!await db.Matters.AnyAsync(m => m.Id == matterId))
		{
			return Results.NotFound(new { error = "Matter not found." });
		}

		var result = await ingestor.IngestAsync(matterId, request.SourceRef, request.Content);
		return Results.Ok(new
		{
			documentId = result.Document?.Id,
			chunkCount = result.ChunkCount,
			skipped = result.Skipped,
		});
	});

app.MapPost("/matters/{matterId:guid}/ask",
	async (Guid matterId, AskRequest request, IQuestionAnswerer answerer, DiscoveryDbContext db) =>
	{
		if (string.IsNullOrWhiteSpace(request.Question))
		{
			return Results.BadRequest(new { error = "Question is required." });
		}
		if (!await db.Matters.AnyAsync(m => m.Id == matterId))
		{
			return Results.NotFound(new { error = "Matter not found." });
		}

		var answer = await answerer.AnswerAsync(matterId, request.Question);
		return Results.Ok(new
		{
			answered = answer.Answered,
			answer = answer.Text,
			citations = answer.Citations.Select(c => new { c.ChunkId, c.DocumentSourceRef }),
		});
	});

app.Run();

namespace Discovery.Api
{
	public sealed record CreateMatterRequest(string Name);
	public sealed record IngestDocumentRequest(string SourceRef, string Content);
	public sealed record AskRequest(string Question);
}
