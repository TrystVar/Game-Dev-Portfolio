using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Failure paths and HTML-validity basics for issue #12 (layout, nav, footer, CSS).</summary>
public partial class LayoutEdgeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Pages = ["/", "/cv"];

    public static TheoryData<string> PagePaths => new(Pages);

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Head_request_returns_200_with_html(string path)
    {
        var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(HttpMethod.Head, path));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/cv/")]
    [InlineData("/CV")]
    [InlineData("/Cv")]
    [InlineData("/cv?x=1&role=y")]
    [InlineData("/cv/?x=1")]
    public async Task Cv_variants_are_served_and_mark_cv_as_current(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var nav = Between(await response.Content.ReadAsStringAsync(), "<nav", "</nav>");
        var current = AnchorRegex().Matches(nav).Where(m => m.Groups[1].Value.Contains("aria-current=\"page\"")).ToList();
        var only = Assert.Single(current);
        Assert.Equal("CV", only.Groups[2].Value.Trim());
    }

    [Theory]
    [InlineData("/?role=tools")]
    [InlineData("/?a=%2Fcv")]
    [InlineData("/index")]
    [InlineData("/Index")]
    public async Task Home_variants_mark_projects_as_current(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var nav = Between(await response.Content.ReadAsStringAsync(), "<nav", "</nav>");
        var only = Assert.Single(AnchorRegex().Matches(nav), m => m.Groups[1].Value.Contains("aria-current=\"page\"", StringComparison.Ordinal));
        Assert.Equal("Projects", only.Groups[2].Value.Trim());
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Post_to_a_page_is_rejected_without_a_server_error(string path)
    {
        var response = await factory.CreateClient().PostAsync(path, new StringContent("a=b", System.Text.Encoding.UTF8, "application/x-www-form-urlencoded"));

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
    }

    [Fact]
    public async Task Error_page_renders_inside_the_layout()
    {
        var response = await factory.CreateClient().GetAsync("/Error");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<html lang=\"en\"", html);
        Assert.Matches(@"<header[\s>]", html);
        Assert.Matches(@"<main [^>]*id=""main""", html);
        Assert.Matches(@"<footer[\s>]", html);
        Assert.Contains("<title>Error - Parsa Fadaeikhedmat</title>", html);
        Assert.DoesNotContain("aria-current", Between(html, "<nav", "</nav>"));
    }

    [Fact]
    public async Task Not_found_response_has_404_and_no_error_leak()
    {
        var response = await factory.CreateClient().GetAsync("/does/not/exist");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("   at ", body);
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Html_basics_single_main_unique_ids_labelled_links(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Single(Regex.Matches(html, @"<main[\s>]"));
        Assert.Single(Regex.Matches(html, @"<header[\s>]"));
        Assert.Single(Regex.Matches(html, @"<footer[\s>]"));
        Assert.StartsWith("<!DOCTYPE html>", html.TrimStart(), StringComparison.OrdinalIgnoreCase);

        var ids = Regex.Matches(html, @"\sid=""([^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());

        foreach (var a in AnchorRegex().Matches(html))
        {
            var m = (Match)a;
            var href = Href(m.Groups[1].Value);
            Assert.False(string.IsNullOrWhiteSpace(href) || href == "#", $"empty href in <a {m.Groups[1].Value}>");
            var text = Regex.Replace(m.Groups[2].Value, "<[^>]+>", "").Trim();
            Assert.False(string.IsNullOrWhiteSpace(text) && !m.Groups[1].Value.Contains("aria-label="), $"link {href} has no accessible name");
        }

        foreach (Match img in Regex.Matches(html, @"<img\s[^>]*>"))
        {
            Assert.Contains("alt=", img.Value);
        }
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Navigation_landmarks_have_unique_labels(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        var labels = Regex.Matches(html, @"<nav\s[^>]*aria-label=""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(Regex.Count(html, @"<nav[\s>]"), labels.Count);
        Assert.Equal(labels.Count, labels.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Headings_never_skip_a_level_and_start_at_h1(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        var levels = Regex.Matches(html, @"<h([1-6])[\s>]").Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.NotEmpty(levels);
        Assert.Equal(1, levels[0]);
        for (var i = 1; i < levels.Count; i++)
        {
            Assert.True(levels[i] <= levels[i - 1] + 1, $"heading jumps h{levels[i - 1]} to h{levels[i]}");
        }
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Every_external_link_is_https_blank_safe_and_announced(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        var external = AnchorRegex().Matches(html).Where(m => Regex.IsMatch(Href(m.Groups[1].Value), "^(https?:)?//")).ToList();
        Assert.NotEmpty(external);
        foreach (var m in external)
        {
            Assert.StartsWith("https://", Href(m.Groups[1].Value));
            Assert.Contains("target=\"_blank\"", m.Groups[1].Value);
            Assert.Contains("rel=\"noopener noreferrer\"", m.Groups[1].Value);
            Assert.Matches(@"class=""visually-hidden""[^>]*>\s*\(opens in a new tab\)", m.Groups[2].Value);
        }
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Only_itch_github_and_linkedin_are_linked_externally_and_there_is_no_mailto(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        var hrefs = Regex.Matches(html, @"href=""([^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.DoesNotContain(hrefs, h => h.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(hrefs, h => h.StartsWith("tel:", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(
            ["https://trystvar.itch.io/", "https://github.com/TrystVar", "https://www.linkedin.com/in/parsa-fadaeikhedmat-b52772174/"],
            hrefs.Where(h => h.Contains("://", StringComparison.Ordinal)).ToList());
        Assert.DoesNotMatch(@"(?i)@[a-z0-9-]+\.[a-z]{2,}", html.Replace("Parsa Fadaeikhedmat", ""));
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Placeholders_are_labelled_not_bare_tbd(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var main = Between(html, "<main", "</main>");

        if (Regex.IsMatch(main, @"(?i)\bTBD\b"))
        {
            Assert.Contains("Placeholder", main);
        }

        Assert.DoesNotMatch(@"<p>\s*TBD\s*</p>", main);
        Assert.DoesNotMatch(@"(?i)lorem ipsum", html);
    }

    [Theory]
    [MemberData(nameof(PagePaths))]
    public async Task Linked_stylesheets_exist_and_are_css(string path)
    {
        var client = factory.CreateClient();
        var html = await client.GetStringAsync(path);

        var sheets = Regex.Matches(html, @"<link\s[^>]*rel=""stylesheet""[^>]*href=""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(3, sheets.Count);
        foreach (var href in sheets)
        {
            var response = await client.GetAsync(href);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData("/css/base.css")]
    [InlineData("/css/components.css")]
    public async Task Every_custom_property_used_is_defined_in_tokens_css(string path)
    {
        var client = factory.CreateClient();
        var tokens = await client.GetStringAsync("/css/tokens.css");
        var css = await client.GetStringAsync(path);

        var defined = Regex.Matches(tokens, @"(--[a-z0-9-]+)\s*:").Select(m => m.Groups[1].Value).ToHashSet();
        var used = Regex.Matches(css, @"var\(\s*(--[a-z0-9-]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(used);
        Assert.All(used, u => Assert.Contains(u, defined));
    }

    [Fact]
    public async Task Base_css_declares_only_the_dark_color_scheme()
    {
        var css = await factory.CreateClient().GetStringAsync("/css/base.css");

        Assert.Matches(@":root\s*\{\s*color-scheme:\s*dark", css);
        Assert.Equal(1, Regex.Count(css, "color-scheme"));
    }

    [Theory]
    [InlineData("/css/base.css")]
    [InlineData("/css/components.css")]
    public async Task Stylesheet_has_no_named_colours_outside_tokens(string path)
    {
        var css = await factory.CreateClient().GetStringAsync(path);

        Assert.DoesNotMatch(@"(?i)(color|background(-color)?|border(-[a-z]+)?|outline|box-shadow)\s*:[^;{}]*\b(white|black|red|blue|green|gray|grey|yellow|orange|purple)\b", css);
    }

    [Fact]
    public async Task Text_is_not_set_directly_on_the_dusk_dither()
    {
        var css = await factory.CreateClient().GetStringAsync("/css/components.css");

        Assert.DoesNotContain("var(--dusk)", css);
        Assert.DoesNotContain("var(--dither-fade)", css);
    }

    [Fact]
    public async Task Main_panel_sits_on_a_solid_surface()
    {
        var css = await factory.CreateClient().GetStringAsync("/css/components.css");

        Assert.Matches(@"\.site-main\s*\{[^}]*background-color:\s*var\(--surface\)", css);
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

    [GeneratedRegex(@"<a\s([^>]*)>(.*?)</a>", RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();

    [GeneratedRegex(@"href=""([^""]*)""")]
    private static partial Regex HrefRegex();

}
