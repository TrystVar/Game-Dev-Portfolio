namespace Portfolio.Tests.E2E;

/// <summary>
/// A browser test. Set <c>PORTFOLIO_SKIP_E2E=1</c> to skip these on a machine without Playwright browsers;
/// without it, a missing browser fails the test with the install command (CI always runs them).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2eFactAttribute : FactAttribute
{
    public E2eFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PORTFOLIO_SKIP_E2E") == "1")
        {
            Skip = "PORTFOLIO_SKIP_E2E=1: browser tests skipped.";
        }
    }
}

/// <summary>A data-driven browser test; skipped like <see cref="E2eFactAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2eTheoryAttribute : TheoryAttribute
{
    public E2eTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("PORTFOLIO_SKIP_E2E") == "1")
        {
            Skip = "PORTFOLIO_SKIP_E2E=1: browser tests skipped.";
        }
    }
}
