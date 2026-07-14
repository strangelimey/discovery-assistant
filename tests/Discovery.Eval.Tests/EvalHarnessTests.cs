using System.Reflection;

namespace Discovery.Eval.Tests;

/// <summary>
/// The evaluation harness lands in M4: golden set, retrieval precision/recall,
/// groundedness, and refusal-correctness scorers, with build-failing thresholds.
/// Until then this project only proves the Eval module is wired into CI.
/// </summary>
public class EvalHarnessTests
{
    [Fact]
    public void Eval_module_is_loadable()
    {
        var assembly = Assembly.Load("Discovery.Eval");
        Assert.NotNull(assembly);
    }
}
