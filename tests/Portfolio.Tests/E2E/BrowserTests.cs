using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Portfolio.Tests.E2E;

/// <summary>Smoke tests that drive Chromium against the real site on a real port.</summary>
[Collection(E2eGroup.Name)]
public sealed class BrowserTests(E2eSite site)
{
    private const string Slug = "el-colorado";

    [E2eFact]
    public async Task Home_ShowsNavIntroBannerAndCards()
    {
        var page = await site.NewPageAsync();
        var response = await page.GotoAsync("/");

        Assert.Equal(200, response!.Status);
        var brand = (await page.Locator(".site-brand__name").InnerTextAsync()).Trim();
        await Expect(page).ToHaveTitleAsync(new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(" - " + brand) + "$"));
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link)).ToHaveCountAsync(2);
        await Expect(page.Locator(".intro-banner")).ToBeVisibleAsync();
        Assert.True(await page.Locator(".project-card").CountAsync() > 0, "No project cards rendered");
        await Expect(page.Locator(".project-card").First.Locator("img")).ToBeVisibleAsync();
    }

    [E2eFact]
    public async Task Home_FilterChipClick_NarrowsCardsAndUpdatesUrl()
    {
        var page = await site.NewPageAsync();
        await page.GotoAsync("/");
        var all = await page.Locator(".project-card, .project-capsule").CountAsync();

        var chip = page.Locator(".filter-chip", new() { HasTextString = "Audio" }).First;
        await chip.ClickAsync();

        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(@"[?&]role=audio", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        await Expect(page.Locator(".filter-chip[aria-current='true']")).ToHaveCountAsync(1);
        var filtered = await page.Locator(".project-card, .project-capsule").CountAsync();
        Assert.InRange(filtered, 1, all - 1);
    }

    [E2eFact]
    public async Task Home_CardLink_OpensTheProjectPage()
    {
        var page = await site.NewPageAsync();
        await page.GotoAsync("/");

        await page.Locator($".project-card a[href='/projects/{Slug}']").ClickAsync();

        await Expect(page).ToHaveURLAsync(site.BaseUrl + $"/projects/{Slug}");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("El Colorado");
    }

    [E2eFact]
    public async Task ProjectPage_ShowsMediaAndLinkBar()
    {
        var page = await site.NewPageAsync();
        var response = await page.GotoAsync($"/projects/{Slug}");

        Assert.Equal(200, response!.Status);
        await Expect(page.Locator(".media-block video")).ToBeVisibleAsync();
        var src = await page.Locator(".media-block video source").GetAttributeAsync("src");
        var media = await page.APIRequest.GetAsync(src!);
        Assert.Equal(200, media.Status);

        var links = page.GetByRole(AriaRole.Navigation, new() { Name = "Project links" }).GetByRole(AriaRole.Link);
        await Expect(links.First).ToBeVisibleAsync();
        await Expect(links.First).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("^https://"));
    }

    [E2eFact]
    public async Task Cv_Renders()
    {
        var page = await site.NewPageAsync();
        var response = await page.GotoAsync("/cv");

        Assert.Equal(200, response!.Status);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("CV");
        await Expect(page.Locator("a.site-nav__link[aria-current='page']")).ToHaveTextAsync("CV");
    }

    [E2eFact]
    public async Task UnknownProject_Returns404()
    {
        var page = await site.NewPageAsync();
        var response = await page.GotoAsync("/projects/no-such-project");

        Assert.Equal(404, response!.Status);
    }
}
