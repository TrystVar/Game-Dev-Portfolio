using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Routing, shared layout, navigation, error page and footer behaviour.</summary>
public partial class PageTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string EmailPattern = @"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+\.[A-Za-z]{2,}";

    [Theory]
    [InlineData("/")]
    [InlineData("/cv")]
    [InlineData("/Error")]
    public async Task Page_returns_200_html(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/nope")]
    [InlineData("/cv/extra")]
    [InlineData("/Index/extra")]
    [InlineData("/Privacy")]
    [InlineData("/%2e%2e/appsettings.json")]
    public async Task Unknown_route_returns_404_without_leaking_errors(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("   at ", body);
    }

    [Theory]
    [MemberData(nameof(TestSite.RoutedPages), MemberType = typeof(TestSite))]
    public async Task Post_to_a_page_is_rejected_without_a_server_error(string path)
    {
        var response = await factory.CreateClient().PostAsync(path, new StringContent("a=b", System.Text.Encoding.UTF8, "application/x-www-form-urlencoded"));

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
    }

    [Theory]
    [MemberData(nameof(TestSite.AllPages), MemberType = typeof(TestSite))]
    public async Task Layout_has_one_of_each_landmark_in_order_and_head_basics(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.StartsWith("<!DOCTYPE html>", html.TrimStart(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<html lang=\"en\">", html);
        Assert.Contains("name=\"viewport\"", html);
        Assert.Matches(@"<title>[^<]+ - Parsa Fadaeikhedmat</title>", html);
        Assert.Matches(@"<nav [^>]*aria-label=""[^""]+""", html);
        Assert.Matches(@"<main [^>]*id=""main""", html);
        foreach (var tag in new[] { "header", "nav", "main", "footer" })
        {
            Assert.Equal(1, Regex.Count(html, $@"<{tag}[\s>]"));
            Assert.Equal(1, Regex.Count(html, $"</{tag}>"));
        }

        Assert.True(html.IndexOf("<header", StringComparison.Ordinal) < html.IndexOf("<main", StringComparison.Ordinal)
            && html.IndexOf("</main>", StringComparison.Ordinal) < html.IndexOf("<footer", StringComparison.Ordinal));
        Assert.Single(Regex.Matches(html, @"<h1[\s>]"));
        var ids = Regex.Matches(html, @"\sid=""([^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.DoesNotContain("@RenderBody", html);
    }

    [Theory]
    [InlineData("/", "Home - Parsa Fadaeikhedmat")]
    [InlineData("/cv", "CV - Parsa Fadaeikhedmat")]
    [InlineData("/Error", "Error - Parsa Fadaeikhedmat")]
    public async Task Title_follows_page_then_name(string path, string title)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Contains($"<title>{title}</title>", html);
    }

    [Theory]
    [InlineData("/", "Projects")]
    [InlineData("/?role=tools", "Projects")]
    [InlineData("/index", "Projects")]
    [InlineData("/cv", "CV")]
    [InlineData("/CV", "CV")]
    [InlineData("/cv/", "CV")]
    [InlineData("/cv?x=1&role=y", "CV")]
    public async Task Nav_points_home_and_cv_and_marks_only_the_current_page(string url, string current)
    {
        var nav = TestSite.Between(await factory.CreateClient().GetStringAsync(url), "<nav", "</nav>");

        var links = TestSite.Anchor().Matches(nav).ToDictionary(m => m.Groups[2].Value.Trim(), m => m.Groups[1].Value);
        Assert.Equal("/", TestSite.Attr(links["Projects"], "href"));
        Assert.Equal("/cv", TestSite.Attr(links["CV"], "href"));
        Assert.Equal(1, Regex.Count(nav, "aria-current"));
        Assert.Contains("aria-current=\"page\"", links[current]);
    }

    [Fact]
    public async Task Error_page_is_friendly_links_home_and_marks_no_nav_item_current()
    {
        var html = await factory.CreateClient().GetStringAsync("/Error");
        var main = TestSite.Between(html, "<main", "</main>");

        foreach (var forbidden in new[] { "Development", "ASPNETCORE_ENVIRONMENT", "text-danger" })
        {
            Assert.DoesNotContain(forbidden, html, StringComparison.Ordinal);
        }

        Assert.Matches(@"<a [^>]*href=""/""[^>]*>[^<]*\S[^<]*</a>", main);
        Assert.DoesNotContain("aria-current", TestSite.Between(html, "<nav", "</nav>"));
    }

    [Theory]
    [MemberData(nameof(TestSite.AllPages), MemberType = typeof(TestSite))]
    public async Task Footer_links_are_the_expected_https_links_that_open_safely_and_there_is_no_email(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var footer = TestSite.Between(html, "<footer", "</footer>");
        var anchors = TestSite.Anchor().Matches(footer);

        Assert.Equal(TestSite.FooterHrefs, anchors.Select(a => TestSite.Attr(a.Groups[1].Value, "href")).ToArray());
        foreach (Match a in anchors)
        {
            var attrs = a.Groups[1].Value;
            Assert.Equal("_blank", TestSite.Attr(attrs, "target"));
            var rel = TestSite.Attr(attrs, "rel").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Contains("noopener", rel);
            Assert.Contains("noreferrer", rel);
            Assert.Contains("(opens in a new tab)", a.Groups[2].Value);
        }

        // The contact note is plain text, and no other absolute link or address exists on the page.
        Assert.Matches(@"<li class=""site-footer__note"">" + Regex.Escape(TestSite.NoteText) + "</li>", footer);
        // <main> is excluded because project links live there; only site chrome is checked.
        var outsideMain = Regex.Replace(html, "(?s)<main.*?</main>", "");
        var hrefs = Regex.Matches(outsideMain, @"href=""([^""]*)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(TestSite.FooterHrefs, hrefs.Where(h => h.Contains("://", StringComparison.Ordinal)).ToArray());
        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tel:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(EmailPattern, html);
    }

    [Fact]
    public void Email_address_never_appears_in_src_sources()
    {
        var src = Path.GetFullPath(Path.Combine(RepoPaths.WebRoot, ".."));
        var binary = new[] { ".woff2", ".woff", ".ttf", ".otf", ".png", ".jpg", ".ico", ".webp" };
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !binary.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Where(f => !f.StartsWith(Path.Combine(RepoPaths.Wwwroot, "fonts") + Path.DirectorySeparatorChar, StringComparison.Ordinal)) // third-party licence texts
            .ToList();
        Assert.NotEmpty(files);

        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            Assert.False(Regex.IsMatch(text, EmailPattern), $"email-like address in {f}");
            Assert.False(text.Contains("mailto:", StringComparison.OrdinalIgnoreCase), f);
        }
    }
}
