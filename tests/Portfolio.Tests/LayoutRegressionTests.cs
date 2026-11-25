using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Regression tests for the round-1 review findings of issue #12 (layout, error page, overflow, placeholder).</summary>
public partial class LayoutRegressionTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const double OldDenseBandRem = 4;

    private static TokenSheet Sheet(string file) =>
        TokenSheet.Parse(File.ReadAllText(Path.Combine(RepoPaths.WebRoot, "wwwroot", "css", file)));

    /// <summary>Declarations of every rule whose selector list contains <paramref name="selector"/> (any context).</summary>
    private static Dictionary<string, string> Declared(TokenSheet sheet, string selector, string context = "")
    {
        var result = new Dictionary<string, string>();
        foreach (var rule in sheet.Rules.Where(r => r.Context == context
                     && r.Selector.Split(',').Select(s => s.Trim()).Contains(selector)))
        {
            foreach (var (name, value) in rule.Declarations)
            {
                result[name] = value;
            }
        }

        return result;
    }

    private static double Rem(string value)
    {
        var m = RemRegex().Match(value);
        Assert.True(m.Success, $"Expected a rem length, got '{value}'");
        return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // 1. Dither fade must be visible: header transparent, brand/nav solid, bands extend past the header.

    [Fact]
    public void Site_header_has_no_solid_background_or_bottom_border_so_the_dither_shows()
    {
        var header = Declared(Sheet("components.css"), ".site-header");

        Assert.DoesNotContain(header.Keys, k => k is "background" or "background-color" or "background-image");
        Assert.DoesNotContain(header.Keys, k => k.StartsWith("border-bottom", StringComparison.Ordinal) || k == "border");
    }

    [Theory]
    [InlineData(".site-brand")]
    [InlineData(".site-nav")]
    public void Brand_and_nav_keep_a_solid_surface_panel_for_text_contrast(string selector)
    {
        var decl = Declared(Sheet("components.css"), selector);

        Assert.Equal("var(--surface)", decl["background-color"]);
    }

    [Fact]
    public void Dither_fade_bands_use_the_fade_token_and_reach_past_the_old_4rem_band()
    {
        var sheet = Sheet("base.css");
        var before = Declared(sheet, "body::before");
        var after = Declared(sheet, "body::after");

        Assert.Contains("var(--dither-fade)", before["background-image"]);
        Assert.Contains("var(--dither-fade)", after["background-image"]);

        var denseHeight = Rem(before["height"]);
        var sparseTop = Rem(after["top"]);
        var sparseEnd = sparseTop + Rem(after["height"]);

        Assert.True(denseHeight > OldDenseBandRem, $"Dense band {denseHeight}rem is not taller than the old {OldDenseBandRem}rem");
        Assert.True(sparseEnd > denseHeight, "Sparse band must reach beyond the dense band");
        Assert.True(sparseEnd > OldDenseBandRem * 2, $"Fade ends at {sparseEnd}rem, too short to be visible below the header");
        Assert.True(sparseTop <= denseHeight, "Sparse band must start where the dense band ends (no gap)");
    }

    [Fact]
    public void Dither_fade_bands_sit_behind_content_and_do_not_catch_pointer_events()
    {
        var sheet = Sheet("base.css");
        foreach (var selector in new[] { "body::before", "body::after" })
        {
            var d = Declared(sheet, selector);
            Assert.Equal("-1", d["z-index"]);
            Assert.Equal("none", d["pointer-events"]);
        }

        Assert.Equal("isolate", Declared(sheet, "body")["isolation"]);
    }

    // 2. Error page.

    [Fact]
    public async Task Error_page_is_a_friendly_page_in_the_layout_without_dev_details()
    {
        var response = await factory.CreateClient().GetAsync("/Error");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Matches(@"<header[\s>]", html);
        Assert.Matches(@"<footer[\s>]", html);

        var h1s = H1Regex().Matches(html);
        var h1 = Assert.Single(h1s);
        Assert.Equal("Something went wrong.", h1.Groups[1].Value.Trim());

        foreach (var forbidden in new[] { "Development", "ASPNETCORE_ENVIRONMENT", "text-danger" })
        {
            Assert.DoesNotContain(forbidden, html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Error_page_links_back_home_from_the_main_content()
    {
        var html = await factory.CreateClient().GetStringAsync("/Error");
        var main = html[html.IndexOf("<main", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];

        Assert.Matches(@"<a [^>]*href=""/""[^>]*>[^<]*\S[^<]*</a>", main);
    }

    [Fact]
    public async Task Error_page_shows_request_id_in_code_element_when_present()
    {
        var html = await factory.CreateClient().GetStringAsync("/Error");

        // The page sets an id on every GET (Activity id or TraceIdentifier), so it must be shown.
        var m = RequestIdRegex().Match(html);
        Assert.True(m.Success, "Expected 'Request ID:' followed by a <code> element");
        Assert.False(string.IsNullOrWhiteSpace(m.Groups[1].Value));
    }

    // 3. Overflow handling.

    [Theory]
    [InlineData("base.css")]
    [InlineData("components.css")]
    public void Stylesheets_never_clip_horizontal_overflow_on_page_roots(string file)
    {
        var sheet = Sheet(file);

        Assert.DoesNotContain("overflow-x: hidden", sheet.Source);
        foreach (var rule in sheet.Rules.Where(r => r.Selector.Split(',').Select(s => s.Trim()).Any(s => s is "html" or "body" or ":root")))
        {
            Assert.DoesNotContain(rule.Declarations, d => d.Key is "overflow" or "overflow-x" && d.Value.Contains("hidden", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Code_wraps_long_tokens()
    {
        Assert.Equal("anywhere", Declared(Sheet("base.css"), "code")["overflow-wrap"]);
    }

    [Theory]
    [InlineData(".site-header__inner")]
    [InlineData(".site-footer__inner")]
    [InlineData(".site-main")]
    [InlineData(".site-brand")]
    [InlineData(".site-nav")]
    [InlineData(".site-footer__list li")]
    public void Flex_and_grid_children_can_shrink_below_content_width(string selector)
    {
        Assert.Equal("0", Declared(Sheet("components.css"), selector)["min-width"]);
    }

    // 4. Index placeholder.

    [Fact]
    public async Task Index_shows_final_placeholder_text_with_portfolio_heading()
    {
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("Placeholder: projects will be listed here soon.", html);
        Assert.DoesNotContain("Stage 3", html, StringComparison.Ordinal);
        Assert.DoesNotContain("TBD", html, StringComparison.Ordinal);
        var h1 = Assert.Single(H1Regex().Matches(html));
        Assert.Equal("Portfolio", h1.Groups[1].Value.Trim());
    }

    [GeneratedRegex(@"(\d+(?:\.\d+)?)rem")]
    private static partial Regex RemRegex();

    [GeneratedRegex(@"<h1[^>]*>(.*?)</h1>", RegexOptions.Singleline)]
    private static partial Regex H1Regex();

    [GeneratedRegex(@"Request ID:</strong>\s*<code>([^<]*)</code>")]
    private static partial Regex RequestIdRegex();
}
