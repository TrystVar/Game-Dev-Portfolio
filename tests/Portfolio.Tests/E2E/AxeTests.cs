using Xunit.Sdk;

namespace Portfolio.Tests.E2E;

/// <summary>axe-core scans (WCAG 2.0/2.1 A and AA rules) of every page type, with zero violations allowed.</summary>
[Collection(E2eGroup.Name)]
public sealed class AxeTests(E2eSite site)
{
    public static TheoryData<string> Pages => new()
    {
        "/",
        "/?role=audio",
        "/projects/el-colorado",
        "/projects/entomo",
        "/cv",
        "/Error",
    };

    // /Error is a routed page: opened directly (no failed request behind it) it renders with 200, so 200 is asserted like the others.
    [E2eTheory]
    [MemberData(nameof(Pages))]
    public Task Page_HasNoWcagViolations(string path) => site.AssertNoViolationsAsync(path);

    [E2eFact]
    public async Task Scanner_ReportsAKnownViolation()
    {
        var page = await site.NewPageAsync();
        await page.SetContentAsync("<!doctype html><html><body><img src=\"x.png\"></body></html>");

        var violations = await E2eSite.ScanAsync(page);

        Assert.Contains(violations, v => v.Id == "image-alt");
    }

    [E2eFact]
    public async Task OpenHelper_FailsOnAnUnexpectedStatus()
    {
        // A 404 path scanned with the default expectation must fail loudly instead of scanning an empty page.
        var ex = await Assert.ThrowsAsync<TrueException>(() => site.AssertNoViolationsAsync("/projects/no-such-project"));
        Assert.Contains("404", ex.Message, StringComparison.Ordinal);

        // ...and even when 404 is expected, the empty 404 body fails the styled-page check: a 404 page cannot pass by design.
        await Assert.ThrowsAsync<TrueException>(() => site.OpenAsync("/projects/no-such-project", expectedStatus: 404));
    }
}
