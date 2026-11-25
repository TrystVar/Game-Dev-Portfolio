using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Acceptance criteria of issue #12: shared layout, header, nav and footer.</summary>
public partial class LayoutTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    public async Task Page_returns_200_html(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/cv/extra")]
    [InlineData("/nope")]
    public async Task Unknown_route_returns_404(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    public async Task Layout_has_lang_viewport_and_landmarks(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Contains("<html lang=\"en\"", html);
        Assert.Contains("name=\"viewport\"", html);
        Assert.Matches(@"<header[\s>]", html);
        Assert.Matches(@"<nav [^>]*aria-label=""[^""]+""", html);
        Assert.Matches(@"<main [^>]*id=""main""", html);
        Assert.Matches(@"<footer[\s>]", html);
    }

    [Theory]
    [InlineData("/", "Home - Parsa Fadaeikhedmat")]
    [InlineData("/cv", "CV - Parsa Fadaeikhedmat")]
    public async Task Title_follows_page_then_name(string path, string title)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Contains($"<title>{title}</title>", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    public async Task Page_has_exactly_one_h1(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Single(H1Regex().Matches(html));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    public async Task Header_shows_name_and_itch_secondary_line(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var header = TestSite.Between(html, "<header", "</header>");

        Assert.Contains("Parsa Fadaeikhedmat", header);
        Assert.Contains("TrystVar on itch.io", header);
    }

    [Theory]
    [InlineData("/", "Projects", "CV")]
    [InlineData("/cv", "CV", "Projects")]
    public async Task Nav_links_point_home_and_cv_and_mark_the_current_page(string path, string current, string other)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var nav = TestSite.Between(html, "<nav", "</nav>");

        var links = TestSite.Anchor().Matches(nav).ToDictionary(m => m.Groups[2].Value.Trim(), m => m.Groups[1].Value);
        Assert.Equal("/", TestSite.Attr(links["Projects"], "href"));
        Assert.Equal("/cv", TestSite.Attr(links["CV"], "href"));
        Assert.Contains("aria-current=\"page\"", links[current]);
        Assert.DoesNotContain("aria-current", links[other]);
        Assert.Equal(1, Regex.Count(nav, "aria-current"));
    }

    [Fact]
    public async Task Cv_page_is_a_labelled_placeholder()
    {
        var html = await factory.CreateClient().GetStringAsync("/cv");

        Assert.Contains("CV: coming in Stage 4", html);
    }

    [Theory]
    [InlineData("/css/base.css")]
    [InlineData("/css/components.css")]
    public async Task Stylesheet_has_balanced_braces(string path)
    {
        var css = await factory.CreateClient().GetStringAsync(path);

        Assert.Equal(css.Count(c => c == '{'), css.Count(c => c == '}'));
    }

    [Fact]
    public async Task Base_css_declares_color_scheme_focus_ring_and_reduced_motion()
    {
        var css = await factory.CreateClient().GetStringAsync("/css/base.css");

        Assert.Contains("color-scheme", css);
        Assert.Contains(":focus-visible", css);
        Assert.Contains("var(--focus-ring)", css);
        Assert.Contains("prefers-reduced-motion", css);
        Assert.Contains("image-rendering: pixelated", css);
    }

    [GeneratedRegex(@"<h1[\s>]")]
    private static partial Regex H1Regex();
}
