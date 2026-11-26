using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Portfolio.Tests.E2E;

/// <summary>Edge and failure paths for the browser smoke tests: keyboard, mini projects, empty filter, phone width, unlisted slugs.</summary>
[Collection(E2eGroup.Name)]
public sealed class ExtraBrowserTests(E2eSite site)
{
    [E2eFact]
    public async Task Stylesheets_AreServedWithContentAndApplied()
    {
        var page = await site.NewPageAsync();
        var sheets = new List<string>();
        page.Response += (_, r) =>
        {
            if (r.Url.Contains("/css/", StringComparison.Ordinal))
            {
                sheets.Add(r.Url);
            }
        };
        await page.GotoAsync("/");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.NotEmpty(sheets);
        foreach (var url in sheets)
        {
            var body = await page.APIRequest.GetAsync(url, new() { Headers = new Dictionary<string, string> { ["Accept-Encoding"] = "gzip, br" } });
            Assert.Equal(200, body.Status);
            Assert.True((await body.BodyAsync()).Length > 0, $"{url} is served empty");
        }

        var background = await page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
        Assert.NotEqual("rgba(0, 0, 0, 0)", background);
    }

    [E2eFact]
    public async Task FilterChip_IsReachableAndActivatableByKeyboard()
    {
        var page = await site.NewPageAsync();
        await page.GotoAsync("/");

        var chip = page.Locator(".filter-chip", new() { HasTextString = "Audio" }).First;
        await chip.FocusAsync();
        await Expect(chip).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex(@"[?&]role=audio", RegexOptions.IgnoreCase));
        await Expect(page.Locator(".filter-chip[aria-current='true']")).ToHaveCountAsync(1);
    }

    [E2eFact]
    public async Task FilterChips_AreInTheTabOrder()
    {
        var page = await site.NewPageAsync();
        await page.GotoAsync("/");
        var chipCount = await page.Locator(".filter-chip").CountAsync();
        Assert.True(chipCount > 0, "No filter chips rendered");

        var reached = 0;
        for (var i = 0; i < 60 && reached < chipCount; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            if (await page.EvaluateAsync<bool>("document.activeElement?.classList.contains('filter-chip') === true"))
            {
                reached++;
            }
        }

        Assert.Equal(chipCount, reached);
    }

    [E2eFact]
    public async Task MiniProject_CapsuleOpensItsDetailPage()
    {
        var page = await site.NewPageAsync();
        await page.GotoAsync("/");

        var link = page.Locator(".project-capsule__link").First;
        var title = (await link.InnerTextAsync()).Trim();
        await link.ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex(@"/projects/[^/?]+$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(title);
        await Expect(page.Locator("main")).ToBeVisibleAsync();
    }

    [E2eFact]
    public Task MiniProjectPage_HasNoWcagViolations() => site.AssertNoViolationsAsync("/projects/baboons-of-babel");

    [E2eFact]
    public async Task Filter_WithNoMatch_ShowsEmptyMessageAndNoCards()
    {
        var page = await site.NewPageAsync();
        // Find a valid role chip and a valid type chip whose combination matches nothing.
        await page.GotoAsync("/");
        var hrefs = await page.Locator(".filter-chip").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href'))");
        var roles = hrefs.Where(h => h.Contains("role=")).ToList();
        var types = hrefs.Where(h => h.Contains("type=")).ToList();
        Assert.NotEmpty(roles);
        Assert.NotEmpty(types);

        string? empty = null;
        foreach (var r in roles)
        {
            foreach (var t in types)
            {
                var q = Regex.Match(r, @"role=[^&]+").Value + "&" + Regex.Match(t, @"type=[^&]+").Value;
                await page.GotoAsync("/?" + q);
                if (await page.Locator(".filter-empty").CountAsync() > 0)
                {
                    empty = q;
                    break;
                }
            }

            if (empty is not null)
            {
                break;
            }
        }

        Assert.True(empty is not null, "No role+type combination produced an empty result; cannot exercise the empty state.");
        await Expect(page.Locator(".filter-empty")).ToBeVisibleAsync();
        await Expect(page.Locator(".project-card, .project-capsule")).ToHaveCountAsync(0);
        await Expect(page.Locator(".filter-empty a")).ToHaveAttributeAsync("href", "/");
    }

    [E2eTheory]
    [InlineData("/")]
    [InlineData("/?role=audio")]
    [InlineData("/projects/el-colorado")]
    [InlineData("/cv")]
    public async Task PhoneViewport_HasNoWcagViolationsAndNoHorizontalScroll(string path)
    {
        var page = await site.OpenAsync(path, width: 375, height: 812);
        var violations = await E2eSite.ScanAsync(page);
        Assert.True(violations.Length == 0, E2eSite.Describe($"{path} (375px)", violations));

        var offenders = await page.EvaluateAsync<string[]>(
            "() => document.documentElement.scrollWidth <= document.documentElement.clientWidth ? [] : "
            + "[...document.querySelectorAll('body *')].filter(e => e.getBoundingClientRect().right > document.documentElement.clientWidth + 0.5)"
            + ".slice(0, 5).map(e => e.tagName.toLowerCase() + '.' + e.getAttribute('class') + ' w=' + Math.round(e.getBoundingClientRect().width) + ' parent=' + e.parentElement.getAttribute('class') + ':' + Math.round(e.parentElement.getBoundingClientRect().width) + ' right=' + Math.round(e.getBoundingClientRect().right))");
        Assert.True(offenders.Length == 0, $"{path} scrolls horizontally at 375px; first offenders: {string.Join("; ", offenders)}");
    }

    [E2eTheory]
    [InlineData("/projects/_template")]
    [InlineData("/projects/EL-COLORADO-x")]
    [InlineData("/projects/..%2Fsite")]
    public async Task UnlistedProjectSlug_Returns404InTheBrowser(string path)
    {
        var page = await site.NewPageAsync();
        var response = await page.GotoAsync(path);

        Assert.Equal(404, response!.Status);
    }
}
