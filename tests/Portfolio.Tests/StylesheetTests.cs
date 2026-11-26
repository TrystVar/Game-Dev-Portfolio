using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Design-token rules, colour discipline, dark-only theme, fonts and no third-party requests.</summary>
public partial class StylesheetTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Sheets = ["tokens.css", "base.css", "components.css"];

    public static TheoryData<string, string, double> ContrastPairs() => new()
    {
        { "--text", "--bg", 4.5 },
        { "--text", "--surface", 4.5 },
        { "--text-muted", "--bg", 4.5 },
        { "--text-muted", "--surface", 4.5 },
        { "--text-muted", "--night-2", 4.5 },
        { "--link", "--bg", 4.5 },
        { "--link", "--surface", 4.5 },
        { "--focus-ring", "--bg", 3.0 },
        { "--focus-ring", "--surface", 3.0 },
        { "--border-strong", "--bg", 3.0 },
    };

    [Theory]
    [MemberData(nameof(TestSite.AllPages), MemberType = typeof(TestSite))]
    public async Task Pages_link_the_three_stylesheets_in_order_and_they_are_served_as_css(string path)
    {
        var client = factory.CreateClient();
        var html = await client.GetStringAsync(path);

        var hrefs = Regex.Matches(html, @"<link\s[^>]*rel=""stylesheet""[^>]*href=""([^""]+)""").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        Assert.Equal(3, hrefs.Count);
        Assert.StartsWith("/css/tokens", hrefs[0], StringComparison.Ordinal);
        Assert.StartsWith("/css/base", hrefs[1], StringComparison.Ordinal);
        Assert.StartsWith("/css/components", hrefs[2], StringComparison.Ordinal);
        foreach (var href in hrefs)
        {
            var response = await client.GetAsync(href);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/css/does-not-exist.css")).StatusCode);
    }

    [Fact]
    public void Tokens_css_holds_only_custom_properties_on_root()
    {
        var css = RepoPaths.ReadCss("tokens.css");
        var sheet = TokenSheet.Parse(css);

        Assert.NotEmpty(sheet.Rules);
        Assert.All(sheet.Rules, rule => Assert.StartsWith(":root", rule.Selector));
        Assert.All(sheet.Rules.SelectMany(r => r.Declarations), d => Assert.StartsWith("--", d.Key));
        Assert.DoesNotContain("@font-face", css, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("url(", css, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_var_reference_resolves_to_a_defined_token()
    {
        var defined = TokenSheet.Parse(RepoPaths.ReadCss("tokens.css")).Root().Keys.ToHashSet();
        var sources = Sheets.Select(RepoPaths.ReadCss)
            .Concat(Directory.EnumerateFiles(Path.Combine(RepoPaths.WebRoot, "Pages"), "*.cshtml", SearchOption.AllDirectories).Select(File.ReadAllText));

        var undefined = sources.SelectMany(s => VarReference().Matches(s).Select(m => m.Groups[1].Value)).Distinct().Except(defined).ToList();

        Assert.Empty(undefined);
    }

    [Theory]
    [MemberData(nameof(ContrastPairs))]
    public void Text_and_focus_pairs_meet_wcag_contrast(string foreground, string background, double minimum)
    {
        var sheet = TokenSheet.Parse(RepoPaths.ReadCss("tokens.css"));

        var ratio = Wcag.Contrast(sheet.Resolve(foreground), sheet.Resolve(background));

        Assert.True(ratio >= minimum, $"{foreground} on {background} is {ratio:0.00}:1, needs {minimum}:1");
    }

    [Fact]
    public void Contrast_helper_matches_a_known_ratio() =>
        Assert.Equal(21.0, Wcag.Contrast("#000000", "#ffffff"), 2);

    [Fact]
    public void Dusk_dither_is_never_used_behind_component_text()
    {
        // --dusk fails AA for text (see tokens.css), so components must not use it directly.
        var css = RepoPaths.ReadCss("components.css");

        Assert.DoesNotContain("var(--dusk)", css);
        Assert.DoesNotContain("var(--dither-fade)", css);
    }

    [Fact]
    public void Colour_values_appear_only_in_tokens_css()
    {
        var offenders = new List<string>();
        var roots = new[] { RepoPaths.Wwwroot, Path.Combine(RepoPaths.WebRoot, "Pages") };
        var extensions = new[] { ".css", ".cshtml", ".js", ".mjs", ".html", ".svg" };

        foreach (var file in roots.SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories)))
        {
            if (!extensions.Contains(Path.GetExtension(file).ToLowerInvariant()) || Path.GetFileName(file) == "tokens.css")
            {
                continue;
            }

            var text = File.ReadAllText(file);
            var named = Path.GetExtension(file) == ".css" && NamedColour().IsMatch(text);
            if (HexColour().IsMatch(text) || FunctionalColour().IsMatch(text) || named)
            {
                offenders.Add(Path.GetRelativePath(RepoPaths.Root, file));
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Theme_is_dark_only()
    {
        var offenders = new List<string>();
        var files = Directory.EnumerateFiles(RepoPaths.Wwwroot, "*.css", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(RepoPaths.WebRoot, "Pages"), "*.cs*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(RepoPaths.Wwwroot, "*.js", SearchOption.AllDirectories));

        foreach (var file in files)
        {
            if (Regex.IsMatch(File.ReadAllText(file), @"(?i)\blight\b|data-theme|prefers-color-scheme|theme-toggle|color-scheme:\s*[^;]*light"))
            {
                offenders.Add(Path.GetRelativePath(RepoPaths.Root, file));
            }
        }

        Assert.Empty(offenders);
        var css = RepoPaths.ReadCss("base.css");
        Assert.Matches(@":root\s*\{\s*color-scheme:\s*dark", css);
        Assert.Equal(1, Regex.Count(css, "color-scheme"));
    }

    [Fact]
    public void Base_css_keeps_a_focus_ring_and_honours_reduced_motion()
    {
        var css = RepoPaths.ReadCss("base.css");

        Assert.Matches(@":focus-visible\s*\{[^}]*var\(--focus-ring\)", css);
        Assert.Matches(@"@media \(prefers-reduced-motion: reduce\)[^{]*\{[^@]*transition:\s*none", css);
    }

    [Theory]
    [InlineData("/fonts/SourceSerif4-Regular.ttf")]
    [InlineData("/fonts/SourceSerif4-Bold.ttf")]
    [InlineData("/fonts/Pixelta.ttf")]
    public async Task Font_is_served_with_a_font_content_type(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("font", response.Content.Headers.ContentType?.MediaType ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.True((await response.Content.ReadAsByteArrayAsync()).Length > 1000, $"{path} is suspiciously small");
    }

    [Fact]
    public async Task Every_stylesheet_url_is_a_local_file_that_is_served_and_nothing_is_imported()
    {
        var client = factory.CreateClient();

        foreach (var sheet in Sheets)
        {
            var css = RepoPaths.ReadCss(sheet);
            Assert.DoesNotContain("@import", css, StringComparison.OrdinalIgnoreCase);
            foreach (Match m in UrlPattern().Matches(css))
            {
                var reference = m.Groups[1].Value;
                Assert.DoesNotMatch(@"^(https?:)?//", reference);
                var onDisk = Path.GetFullPath(Path.Combine(RepoPaths.Wwwroot, "css", reference));
                Assert.True(File.Exists(onDisk), $"{sheet}: url({reference}) has no file");
                var served = "/" + Path.GetRelativePath(RepoPaths.Wwwroot, onDisk).Replace('\\', '/');
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(served)).StatusCode);
            }
        }
    }

    [Theory]
    [MemberData(nameof(TestSite.AllPages), MemberType = typeof(TestSite))]
    public async Task Page_makes_no_third_party_requests(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<iframe", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"(?:src|srcset|action)=""(https?:)?//", html);
        Assert.DoesNotMatch(@"<link\s[^>]*href=""(https?:)?//", html);
        foreach (Match img in Regex.Matches(html, @"<img\s[^>]*?src=""([^""]*)""", RegexOptions.IgnoreCase))
        {
            Assert.StartsWith("/media/", img.Groups[1].Value);
        }
    }

    [GeneratedRegex(@"var\(\s*(--[\w-]+)")]
    private static partial Regex VarReference();

    [GeneratedRegex(@"url\(\s*[""']?([^""')]+)[""']?\s*\)")]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"(?<![&\w.])#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})\b(?!\s*[=(])")]
    private static partial Regex HexColour();

    [GeneratedRegex(@"\b(?:rgba?|hsla?|hwb|oklch|oklab|lab|lch|light-dark|color-mix)\(", RegexOptions.IgnoreCase)]
    private static partial Regex FunctionalColour();

    [GeneratedRegex(@"(?i)(color|background(-color)?|border(-[a-z]+)?|outline|box-shadow)\s*:[^;{}]*\b(white|black|red|blue|green|gray|grey|yellow|orange|purple)\b")]
    private static partial Regex NamedColour();
}
