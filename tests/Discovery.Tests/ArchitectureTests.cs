using System.Reflection;

namespace Discovery.Tests;

/// <summary>
/// Enforces the dependency rule stated in docs/ARCHITECTURE.md:
/// Discovery.Core depends on nothing; everything depends inward.
/// </summary>
public class ArchitectureTests
{
	[Theory]
	[InlineData("Discovery.Core", new string[0])]
	[InlineData("Discovery.Llm", new[] { "Discovery.Core" })]
	// Guardrails gained Llm in M3: PII redaction decorates the model ports,
	// and those ports live in Llm. Amended here and in ARCHITECTURE.md together.
	[InlineData("Discovery.Guardrails", new[] { "Discovery.Core", "Discovery.Llm" })]
	[InlineData("Discovery.Rag", new[] { "Discovery.Core", "Discovery.Llm" })]
	[InlineData("Discovery.Agent", new[] { "Discovery.Core", "Discovery.Llm" })]
	[InlineData("Discovery.Data", new[] { "Discovery.Core" })]
	public void Module_references_only_its_allowed_Discovery_assemblies(string module, string[] allowed)
	{
		var assembly = Assembly.Load(module);

		var discoveryReferences = assembly.GetReferencedAssemblies()
			.Select(a => a.Name!)
			.Where(name => name.StartsWith("Discovery.", StringComparison.Ordinal))
			.Order()
			.ToArray();

		Assert.Subset(allowed.ToHashSet(), discoveryReferences.ToHashSet());
	}
}
