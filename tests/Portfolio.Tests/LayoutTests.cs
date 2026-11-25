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
        var header = Between(html, "<header", "</header>");

        Assert.Contains("Parsa Fadaeikhedmat", header);
        Assert.Contains("TrystVar on itch.io", header);
    }

    [Theory]
    [InlineData("/", "Projects", "CV")]
    [InlineData("/cv", "CV", "Projects")]
    public async Task Nav_links_point_home_and_cv_and_mark_the_current_page(string path, string current, string other)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var nav = Between(html, "<nav", "</nav>");

        var links = AnchorRegex().Matches(nav).ToDictionary(m => m.Groups[2].Value.Trim(), m => m.Groups[1].Value);
        Assert.Equal("/", Href(links["Projects"]));
        Assert.Equal("/cv", Href(links["CV"]));
        Assert.Contains("aria-current=\"page\"", links[current]);
        Assert.DoesNotContain("aria-current", links[other]);
        Assert.Equal(1, Regex.Count(nav, "aria-current"));
    }

    [Fact]
    public async Task Footer_links_to_itch_profile_as_a_safe_external_link()
    {
        var html = await factory.CreateClient().GetStringAsync("/");
        var footer = Between(html, "<footer", "</footer>");

        var anchor = AnchorRegex().Matches(footer).Single(m => Href(m.Groups[1].Value) == "https://trystvar.itch.io/");
        Assert.Contains("target=\"_blank\"", anchor.Groups[1].Value);
        Assert.Contains("rel=\"noopener noreferrer\"", anchor.Groups[1].Value);
        Assert.Contains("(opens in a new tab)", anchor.Groups[2].Value);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    public async Task Every_blank_target_link_has_noopener_noreferrer(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        var blank = AnchorRegex().Matches(html).Where(m => m.Groups[1].Value.Contains("target=\"_blank\"")).ToList();
        Assert.NotEmpty(blank);
        Assert.All(blank, m => Assert.Contains("rel=\"noopener noreferrer\"", m.Groups[1].Value));
    }

    [Fact]
    public async Task Only_supplied_contact_links_are_rendered()
    {
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.DoesNotContain("mailto:", html);
        Assert.Contains("email hidden due to spam bots :(", html);
        Assert.DoesNotContain("tel:", html);
        var external = Regex.Matches(html, @"href=""(https?://[^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(
            ["https://trystvar.itch.io/", "https://github.com/TrystVar", "https://www.linkedin.com/in/parsa-fadaeikhedmat-b52772174/"],
            external);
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
    public async Task Stylesheet_is_served_as_css(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Stylesheets_are_linked_in_head_in_order_tokens_base_components()
    {
        var html = await factory.CreateClient().GetStringAsync("/");
        var head = html[..html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase)];

        var tokens = head.IndexOf("/css/tokens", StringComparison.Ordinal);
        var baseCss = head.IndexOf("/css/base", StringComparison.Ordinal);
        var components = head.IndexOf("/css/components", StringComparison.Ordinal);
        Assert.True(tokens >= 0 && tokens < baseCss && baseCss < components, "expected tokens < base < components in head");
    }

    [Theory]
    [InlineData("/css/base.css")]
    [InlineData("/css/components.css")]
    public async Task Stylesheet_has_no_hex_colours_and_balanced_braces(string path)
    {
        var css = await factory.CreateClient().GetStringAsync(path);

        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b", css);
        Assert.DoesNotMatch(@"\b(rgb|hsl)a?\(", css);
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

    private static string Between(string html, string start, string end)
    {
        var s = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(s >= 0, $"{start} not found");
        var e = html.IndexOf(end, s, StringComparison.Ordinal);
        Assert.True(e > s, $"{end} not found");
        return html[s..e];
    }

    private static string Href(string attributes) => HrefRegex().Match(attributes).Groups[1].Value;

    [GeneratedRegex(@"<h1[\s>]")]
    private static partial Regex H1Regex();

    [GeneratedRegex(@"<a\s([^>]*)>(.*?)</a>", RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();

    [GeneratedRegex(@"href=""([^""]*)""")]
    private static partial Regex HrefRegex();
}
