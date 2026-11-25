using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>
/// Issue #12 footer links (itch.io, GitHub, LinkedIn) plus structural checks that catch a corrupted
/// shared layout: duplicated or missing markup, stray text, unbalanced tags. No HTML parser is
/// referenced by the test project, so these use regexes over the rendered markup.
/// </summary>
public partial class FooterLinksTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] ExpectedHrefs =
    [
        "https://trystvar.itch.io/",
        "https://github.com/TrystVar",
        "https://www.linkedin.com/in/parsa-fadaeikhedmat-b52772174/",
    ];

    private const string NoteText = "email hidden due to spam bots :(";

    private static readonly string[] ExpectedTexts = ["TrystVar on itch.io", "GitHub", "LinkedIn"];

    public static TheoryData<string> Paths => new() { "/", "/cv", "/Error" };

    private async Task<string> Html(string path) => await factory.CreateClient().GetStringAsync(path);

    private static string Footer(string html)
    {
        var m = FooterRegex().Match(html);
        Assert.True(m.Success, "footer element not found");
        return m.Groups[1].Value;
    }

    [GeneratedRegex(@"<footer[\s>].*?</footer>", RegexOptions.Singleline)]
    private static partial Regex FooterElementRegex();

    [GeneratedRegex(@"<footer[\s>](.*?)</footer>", RegexOptions.Singleline)]
    private static partial Regex FooterRegex();

    [GeneratedRegex(@"<a\s([^>]*)>(.*?)</a>", RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();

    [GeneratedRegex(@"<span class=""visually-hidden"">(.*?)</span>", RegexOptions.Singleline)]
    private static partial Regex HiddenSpanRegex();

    private static string Attr(string attrs, string name)
    {
        var m = Regex.Match(attrs, $@"(?:^|\s){name}=""([^""]*)""");
        return m.Success ? m.Groups[1].Value : "";
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_has_the_three_external_links_in_order_plus_a_plain_text_note(string path)
    {
        var footer = Footer(await Html(path));
        var anchors = AnchorRegex().Matches(footer);

        Assert.Equal(3, anchors.Count);
        Assert.Equal(ExpectedHrefs, anchors.Select(a => Attr(a.Groups[1].Value, "href")).ToArray());
        var items = Regex.Matches(footer, @"<li[^>]*>(.*?)</li>", RegexOptions.Singleline);
        Assert.Equal(4, items.Count);
        var last = items[3].Groups[1].Value;
        Assert.Equal(NoteText, last.Trim());
        Assert.DoesNotContain("<a", last);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_link_texts_are_as_rendered_without_the_hidden_suffix(string path)
    {
        var footer = Footer(await Html(path));
        var texts = AnchorRegex().Matches(footer)
            .Select(a => HiddenSpanRegex().Replace(a.Groups[2].Value, "").Trim())
            .ToArray();

        Assert.Equal(ExpectedTexts, texts);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Each_footer_link_opens_safely_and_announces_the_new_tab(string path)
    {
        var footer = Footer(await Html(path));

        foreach (Match a in AnchorRegex().Matches(footer))
        {
            var attrs = a.Groups[1].Value;
            var href = Attr(attrs, "href");
            Assert.Equal("_blank", Attr(attrs, "target"));
            var rel = Attr(attrs, "rel").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.True(rel.Contains("noopener") && rel.Contains("noreferrer"), $"rel on {href} lacks noopener/noreferrer: {string.Join(' ', rel)}");
            Assert.True(href.StartsWith("https://", StringComparison.Ordinal), $"{href} is not https");

            var hidden = HiddenSpanRegex().Matches(a.Groups[2].Value);
            Assert.Single(hidden);
            Assert.Equal(" (opens in a new tab)", hidden[0].Groups[1].Value);
        }
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_has_no_duplicate_links_no_mailto_and_no_tel(string path)
    {
        var html = await Html(path);
        var hrefs = AnchorRegex().Matches(Footer(html)).Select(a => Attr(a.Groups[1].Value, "href")).ToArray();

        Assert.Equal(hrefs.Length, hrefs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tel:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TBD", html);
        Assert.DoesNotContain("@*", html);
        Assert.DoesNotContain("*@", html);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_list_items_equal_the_number_of_links(string path)
    {
        var footer = Footer(await Html(path));
        var items = Regex.Count(footer, @"<li[\s>]");
        var links = AnchorRegex().Count(footer);

        Assert.Equal(3, links);
        Assert.Equal(4, items);
        Assert.Equal(items, Regex.Count(footer, "</li>"));
        Assert.Single(Regex.Matches(footer, @"<ul[\s>]"));
        Assert.Single(Regex.Matches(footer, "</ul>"));
        // every link sits directly inside its own list item
        Assert.Equal(3, Regex.Count(footer, @"<li>\s*<a [^>]*>.*?</a>\s*</li>", RegexOptions.Singleline));
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Each_landmark_appears_exactly_once(string path)
    {
        var html = await Html(path);

        foreach (var tag in new[] { "html", "head", "body", "header", "nav", "main", "footer", "title" })
        {
            Assert.True(Regex.Count(html, $@"<{tag}[\s>]") == 1, $"<{tag}> opening count != 1");
            Assert.True(Regex.Count(html, $"</{tag}>") == 1, $"</{tag}> closing count != 1");
        }

        Assert.Single(Regex.Matches(html, "<!DOCTYPE html>", RegexOptions.IgnoreCase));
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Structural_tags_are_balanced(string path)
    {
        var html = await Html(path);

        foreach (var tag in new[] { "header", "nav", "main", "footer", "ul", "li", "div", "a", "span", "p", "h1", "section", "article" })
        {
            var open = Regex.Count(html, $@"<{tag}[\s>]");
            var close = Regex.Count(html, $"</{tag}>");
            Assert.True(open == close, $"<{tag}> opens {open} but closes {close}");
        }
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Landmarks_are_in_order_and_not_nested(string path)
    {
        var html = await Html(path);
        var header = html.IndexOf("<header", StringComparison.Ordinal);
        var headerEnd = html.IndexOf("</header>", StringComparison.Ordinal);
        var main = html.IndexOf("<main", StringComparison.Ordinal);
        var mainEnd = html.IndexOf("</main>", StringComparison.Ordinal);
        var footer = html.IndexOf("<footer", StringComparison.Ordinal);
        var footerEnd = html.IndexOf("</footer>", StringComparison.Ordinal);
        var bodyEnd = html.IndexOf("</body>", StringComparison.Ordinal);

        Assert.True(0 < header && header < headerEnd && headerEnd < main && main < mainEnd && mainEnd < footer && footer < footerEnd && footerEnd < bodyEnd,
            "header, main and footer must be sequential siblings in the body");
        Assert.True(html.IndexOf("<body", StringComparison.Ordinal) < header);
        Assert.True(html.IndexOf("</head>", StringComparison.Ordinal) < html.IndexOf("<body", StringComparison.Ordinal));
        Assert.EndsWith("</html>", html.TrimEnd());
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task No_text_outside_landmarks_except_whitespace(string path)
    {
        var html = await Html(path);

        var body = Regex.Match(html, @"<body[^>]*>(.*)</body>", RegexOptions.Singleline).Groups[1].Value;
        var stripped = Regex.Replace(body, @"<(header|main|footer)[\s>].*?</\1>", "", RegexOptions.Singleline);
        Assert.True(string.IsNullOrWhiteSpace(stripped), $"content outside header/main/footer: '{stripped.Trim()}'");

        var beforeHtml = html[..html.IndexOf("<html", StringComparison.Ordinal)];
        Assert.Equal("<!DOCTYPE html>", beforeHtml.Trim(), ignoreCase: true);

        var afterHead = Regex.Match(html, @"</head>(.*)<body", RegexOptions.Singleline).Groups[1].Value;
        Assert.True(string.IsNullOrWhiteSpace(afterHead), $"content between head and body: '{afterHead.Trim()}'");

        var afterBody = html[(html.IndexOf("</body>", StringComparison.Ordinal) + "</body>".Length)..];
        Assert.Equal("</html>", afterBody.Trim());
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_contains_only_label_and_list(string path)
    {
        var footer = Footer(await Html(path));
        var inner = Regex.Match(footer, @"^[^>]*>\s*<div class=""site-footer__inner"">(.*)</div>\s*$", RegexOptions.Singleline);

        Assert.True(inner.Success, "footer must hold a single site-footer__inner div");
        var rest = Regex.Replace(inner.Groups[1].Value, @"<p class=""site-footer__label"">Contact</p>", "");
        rest = Regex.Replace(rest, @"<ul class=""site-footer__list"">.*</ul>", "", RegexOptions.Singleline);
        Assert.True(string.IsNullOrWhiteSpace(rest), $"stray footer content: '{rest.Trim()}'");
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Footer_is_not_duplicated_in_the_markup(string path)
    {
        var html = await Html(path);

        Assert.Single(FooterElementRegex().Matches(html));
        foreach (var href in ExpectedHrefs)
        {
            Assert.Equal(1, Regex.Count(html, $@"href=""{Regex.Escape(href)}"""));
        }

        Assert.Equal(1, Regex.Count(html, @"class=""site-footer__label"""));
        Assert.Equal(1, Regex.Count(html, @"class=""site-footer__list"""));
    }

    [Theory]
    [InlineData("/", "Home")]
    [InlineData("/cv", "CV")]
    [InlineData("/Error", "Error")]
    public async Task Head_is_unchanged(string path, string title)
    {
        var html = await Html(path);
        var head = Regex.Match(html, @"<head>(.*?)</head>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains("<meta charset=\"utf-8\" />", head);
        Assert.Contains("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />", head);
        Assert.Contains($"<title>{title} - Parsa Fadaeikhedmat</title>", head);
        Assert.Equal(2, Regex.Count(head, "<meta "));
        Assert.Equal(3, Regex.Count(head, "<link "));
        Assert.Matches(@"<link rel=""stylesheet"" href=""/css/tokens[^""]*\.css[^""]*""", head);
        Assert.Matches(@"<link rel=""stylesheet"" href=""/css/base[^""]*\.css[^""]*""", head);
        Assert.Matches(@"<link rel=""stylesheet"" href=""/css/components[^""]*\.css[^""]*""", head);
        Assert.Matches(@"<html lang=""en"">", html);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task No_unrendered_razor_or_stray_markup_leaks_into_output(string path)
    {
        var html = await Html(path);

        Assert.DoesNotContain("@RenderBody", html);
        Assert.DoesNotContain("@ViewData", html);
        Assert.DoesNotContain("@(", html);
        Assert.DoesNotContain("@{", html);
        Assert.DoesNotContain("asp-append-version", html);
        Assert.DoesNotContain("~/", html);
        Assert.DoesNotMatch(@"<[a-zA-Z][^<>]*<", html);
    }
}
