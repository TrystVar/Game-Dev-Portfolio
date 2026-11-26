using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #25 criteria 6, 7, 13 and 14 on the real page and stylesheet, not covered by the markup tests.</summary>
public class ProjectCardGridTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<string> HomeAsync()
    {
        var response = await factory.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Heading_outline_is_h1_then_h2_cards_then_h2_section_then_h3_capsules_with_no_skipped_level()
    {
        var main = TestSite.Between(await HomeAsync(), "<main", "</main>");
        var levels = Regex.Matches(main, @"<h([1-6])[\s>]").Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(1, levels[0]);
        Assert.Single(levels, 1);
        for (var i = 1; i < levels.Count; i++)
        {
            Assert.True(levels[i] <= levels[i - 1] + 1, $"heading level jumps from h{levels[i - 1]} to h{levels[i]}");
        }

        Assert.Contains(3, levels);
    }

    [Fact]
    public async Task Capsule_section_is_named_by_a_heading_that_exists_and_is_not_empty()
    {
        var main = TestSite.Between(await HomeAsync(), "<main", "</main>");
        var id = Regex.Match(main, @"<section class=""project-capsules""[^>]*aria-labelledby=""([^""]+)""").Groups[1].Value;

        var heading = Regex.Match(main, $@"<h2[^>]*id=""{Regex.Escape(id)}""[^>]*>(.*?)</h2>", RegexOptions.Singleline);
        Assert.True(heading.Success);
        Assert.False(string.IsNullOrWhiteSpace(heading.Groups[1].Value));
    }

    [Fact]
    public void Card_css_keeps_covers_16_9_and_the_grid_fluid()
    {
        var css = RepoPaths.ReadCss("components.css");

        Assert.Matches(@"\.project-card__cover\s*\{[^}]*aspect-ratio:\s*16\s*/\s*9", css);
        Assert.Matches(@"\.project-card__cover\s*\{[^}]*width:\s*100%", css);
        Assert.Matches(@"\.project-grid\s*\{[^}]*repeat\(auto-fill,\s*minmax\(min\(100%,", css);
    }

    [Fact]
    public void Card_css_stretches_the_title_link_and_shows_the_focus_ring()
    {
        var css = RepoPaths.ReadCss("components.css");

        Assert.Matches(@"\.project-card__link::after[^{]*\{[^}]*position:\s*absolute;[^}]*inset:\s*0", css);
        Assert.Matches(@"\.project-card__link:focus-visible[^{]*\{[^}]*var\(--focus-ring\)", css);
        Assert.Matches(@"\.project-capsule__link:focus-visible[^{]*\{[^}]*var\(--focus-ring\)", css);
        // Where :has() works the ring wraps the whole card/capsule.
        Assert.Matches(@"\.project-card:has\(\.project-card__link:focus-visible\)[^{]*\{[^}]*outline:[^;}]*var\(--focus-ring\)", css);
        Assert.Matches(@"\.project-capsule:has\(\.project-capsule__link:focus-visible\)\s*\{[^}]*outline:[^;}]*var\(--focus-ring\)", css);
    }

    [Fact]
    public void Card_hover_lift_exists_only_inside_the_no_preference_motion_query()
    {
        var css = RepoPaths.ReadCss("components.css");
        var outside = Regex.Replace(css, @"@media \(prefers-reduced-motion: no-preference\)\s*\{(?:[^{}]*\{[^{}]*\})*\s*\}", "");

        Assert.Matches(@"@media \(prefers-reduced-motion: no-preference\)[^{]*\{[^@]*:hover\s*\{[^}]*translateY\(calc\(-1 \* var\(--step\)\)\)", css);
        Assert.DoesNotContain("translateY", outside);
        Assert.DoesNotContain("transition", outside);
    }

    [Fact]
    public void Every_custom_property_the_card_css_uses_is_defined_in_tokens_css()
    {
        var tokens = RepoPaths.ReadCss("tokens.css");
        var css = RepoPaths.ReadCss("components.css");
        var missing = Regex.Matches(css, @"var\((--[\w-]+)").Select(m => m.Groups[1].Value).Distinct()
            .Where(name => !Regex.IsMatch(tokens, $@"{Regex.Escape(name)}\s*:"))
            .ToList();

        Assert.Empty(missing);
    }
}
