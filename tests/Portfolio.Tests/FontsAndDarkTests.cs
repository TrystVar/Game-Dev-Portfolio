using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>
/// Issue #12 owner changes: bundled fonts (Source Serif 4, Pixelta), dark-only theme, and the footer contact note.
/// </summary>
public partial class FontsAndDarkTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string NoteText = "email hidden due to spam bots :(";

    private const string EmailPattern = @"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+\.[A-Za-z]{2,}";

    private static readonly string[] SheetNames = ["tokens.css", "base.css", "components.css"];

    private static readonly string[] AuthoredSheets = ["base.css", "components.css"];

    public static TheoryData<string> Pages => new() { "/", "/cv", "/Error" };

    private static string WebRoot => Path.Combine(RepoPaths.WebRoot, "wwwroot");

    private static string ReadSheet(string name) => File.ReadAllText(Path.Combine(WebRoot, "css", name));

    private static IEnumerable<(string Selector, string Body)> StyleRules(string css)
    {
        var text = CommentPattern().Replace(css, string.Empty);
        foreach (Match m in RulePattern().Matches(text))
        {
            yield return (m.Groups[1].Value.Trim(), m.Groups[2].Value);
        }
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"([^{}]+)\{([^{}]*)\}")]
    private static partial Regex RulePattern();

    [GeneratedRegex(@"url\(\s*[""']?([^""')]+)[""']?\s*\)")]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"<a\s([^>]*)>", RegexOptions.Singleline)]
    private static partial Regex AnchorOpenPattern();

    [Theory]
    [InlineData("base.css")]
    [InlineData("components.css")]
    [InlineData("tokens.css")]
    public async Task Every_url_in_stylesheets_resolves_to_a_file_on_disk_and_is_served(string sheet)
    {
        var css = ReadSheet(sheet);
        var client = factory.CreateClient();

        foreach (Match m in UrlPattern().Matches(css))
        {
            var reference = m.Groups[1].Value;
            Assert.DoesNotMatch(@"^(https?:)?//", reference);
            var onDisk = Path.GetFullPath(Path.Combine(WebRoot, "css", reference));
            Assert.True(File.Exists(onDisk), $"{sheet}: url({reference}) has no file at {onDisk}");
            Assert.StartsWith(WebRoot, onDisk);

            var served = "/" + Path.GetRelativePath(WebRoot, onDisk).Replace('\\', '/');
            var response = await client.GetAsync(served);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{served} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public void Base_css_references_exactly_the_three_shipped_fonts()
    {
        var urls = UrlPattern().Matches(ReadSheet("base.css")).Select(m => m.Groups[1].Value).Order().ToList();

        Assert.Equal(["../fonts/Pixelta.ttf", "../fonts/SourceSerif4-Bold.ttf", "../fonts/SourceSerif4-Regular.ttf"], urls);
    }

    [Fact]
    public void Font_license_files_carry_copyright_and_provenance()
    {
        var ofl = File.ReadAllLines(Path.Combine(WebRoot, "fonts", "OFL-SourceSerif4.txt"));
        Assert.StartsWith("Copyright", ofl[0], StringComparison.Ordinal);
        Assert.Contains("Adobe", ofl[0], StringComparison.Ordinal);

        var pixelta = File.ReadAllText(Path.Combine(WebRoot, "fonts", "LICENSE-Pixelta.txt"));
        Assert.Contains("Blankids Studio", pixelta, StringComparison.Ordinal);
        Assert.Contains("TODO: verify the license permits web embedding/redistribution", pixelta, StringComparison.Ordinal);
    }

    [Fact]
    public void Fonts_directory_contains_only_the_expected_files()
    {
        var files = Directory.EnumerateFiles(Path.Combine(WebRoot, "fonts")).Select(Path.GetFileName).Order().ToList();

        Assert.Equal(["LICENSE-Pixelta.txt", "OFL-SourceSerif4.txt", "Pixelta.ttf", "SourceSerif4-Bold.ttf", "SourceSerif4-Regular.ttf"], files);
    }

    [Theory]
    [InlineData("/fonts/SourceSerif4-Regular.ttf")]
    [InlineData("/fonts/SourceSerif4-Bold.ttf")]
    [InlineData("/fonts/Pixelta.ttf")]
    public async Task Font_is_served_with_a_font_content_type_and_caching_validators(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var type = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
        Assert.True(type.Contains("font", StringComparison.OrdinalIgnoreCase) || type == "application/octet-stream", $"unexpected content type '{type}'");
        Assert.NotEqual("text/html", type);
        var cacheable = response.Headers.ETag is not null || response.Headers.CacheControl is not null || response.Content.Headers.LastModified is not null;
        Assert.True(cacheable, "no ETag, Cache-Control or Last-Modified on font response");
    }

    [Fact]
    public async Task Missing_font_returns_404_not_the_error_page()
    {
        var response = await factory.CreateClient().GetAsync("/fonts/Missing.ttf");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("--font-heading")]
    [InlineData("--font-body")]
    [InlineData("--font-label")]
    public void Font_token_is_used_by_base_or_components_css(string token)
    {
        var used = AuthoredSheets.Any(s => ReadSheet(s).Contains($"var({token})", StringComparison.Ordinal));

        Assert.True(used, $"{token} is declared in tokens.css but never referenced; the font it names is shipped but unused");
    }

    [Fact]
    public void Heading_font_is_applied_to_headings()
    {
        var rules = StyleRules(ReadSheet("base.css")).Where(r => r.Body.Contains("var(--font-heading)")).ToList();

        Assert.Contains(rules, r => r.Selector.Split(',').Select(s => s.Trim()).Contains("h1"));
    }

    [Fact]
    public void Label_font_is_never_applied_to_body_text_or_headings()
    {
        var banned = new Regex(@"(^|[\s,>+~])(\*|html|body|p|h[1-6]|main|\.site-main|\.site-header|\.site-footer)(?![\w-])");
        var offenders = new List<string>();

        foreach (var sheet in SheetNames.Where(s => s != "tokens.css"))
        {
            foreach (var (selector, body) in StyleRules(ReadSheet(sheet)).Where(r => r.Body.Contains("--font-label")))
            {
                if (selector.Split(',').Any(s => banned.IsMatch(s.Trim())))
                {
                    offenders.Add($"{sheet}: {selector}");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Label_font_is_not_set_through_a_raw_family_name()
    {
        // Fonts must be applied through tokens so the fallback stack always travels with them.
        foreach (var sheet in AuthoredSheets)
        {
            var declarations = StyleRules(ReadSheet(sheet))
                .Where(r => !r.Selector.StartsWith("@font-face", StringComparison.Ordinal))
                .SelectMany(r => r.Body.Split(';'))
                .Where(d => d.TrimStart().StartsWith("font-family", StringComparison.Ordinal));

            Assert.All(declarations, d => Assert.Contains("var(--font-", d));
        }
    }

    [Fact]
    public void No_light_theme_leftovers_in_stylesheets_or_pages()
    {
        var offenders = new List<string>();
        var files = Directory.EnumerateFiles(WebRoot, "*.css", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(RepoPaths.WebRoot, "Pages"), "*.cs*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(WebRoot, "*.js", SearchOption.AllDirectories));

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            if (Regex.IsMatch(text, @"(?i)\blight\b|data-theme|prefers-color-scheme|theme-toggle|color-scheme:\s*[^;]*light"))
            {
                offenders.Add(Path.GetRelativePath(RepoPaths.Root, file));
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Color_scheme_is_dark_only()
    {
        var css = ReadSheet("base.css");

        Assert.Matches(@"color-scheme:\s*dark\s*;", css);
        Assert.DoesNotMatch(@"color-scheme:\s*[^;]*\blight\b", css);
    }

    [Fact]
    public void No_test_names_or_test_data_mention_a_light_theme()
    {
        var self = nameof(FontsAndDarkTests) + ".cs";
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoPaths.Root, "tests", "Portfolio.Tests"), "*.cs")
                     .Where(f => Path.GetFileName(f) != self))
        {
            foreach (var line in File.ReadAllLines(file))
            {
                if ((Regex.IsMatch(line, @"(public|private)\s+(async\s+)?(Task|void)\s+\w*[Ll]ight\w*\(")
                    && !line.Contains("no_light", StringComparison.Ordinal))
                    || Regex.IsMatch(line, @"\bLight(Explicit|Media)\b|data-theme"))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {line.Trim()}");
                }
            }
        }

        // The one legitimate mention is the assertion that tokens/base have no light theme.
        Assert.All(offenders, o => Assert.Contains("data-theme", o));
        Assert.DoesNotContain(offenders, o => o.Contains("public"));
    }

    [Fact]
    public void Dark_palette_is_declared_once_each_on_root_and_nowhere_else()
    {
        var css = ReadSheet("tokens.css");

        foreach (var name in new[] { "--night", "--night-2", "--dusk", "--moss", "--bone", "--mist", "--accent" })
        {
            Assert.Single(Regex.Matches(css, $@"(?m)^\s*{Regex.Escape(name)}\s*:"));
        }

        // The dark :root block plus the reduced-motion :root block.
        Assert.Equal(2, Regex.Count(css, @":root\s*\{"));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task No_mailto_and_no_non_https_absolute_href(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);
        var hrefs = AnchorOpenPattern().Matches(html)
            .Select(m => Regex.Match(m.Groups[1].Value, @"(?:^|\s)href=""([^""]*)""").Groups[1].Value)
            .ToList();

        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(hrefs, h => !h.StartsWith("https://", StringComparison.Ordinal) && !h.StartsWith('/') && !h.StartsWith('#'));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Footer_note_is_plain_text_and_no_email_address_is_rendered(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Single(Regex.Matches(html, Regex.Escape(NoteText)));
        Assert.Matches(@"<li class=""site-footer__note"">" + Regex.Escape(NoteText) + "</li>", html);
        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(EmailPattern, html);
    }

    [Fact]
    public void Email_address_never_appears_in_src_sources()
    {
        var src = Path.GetFullPath(Path.Combine(RepoPaths.WebRoot, ".."));
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !new[] { ".woff2", ".woff", ".ttf", ".otf", ".png", ".jpg", ".ico", ".webp" }.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .ToList();
        Assert.NotEmpty(files);

        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            Assert.False(Regex.IsMatch(text, EmailPattern), $"email-like address in {f}");
            Assert.False(text.Contains("mailto:", StringComparison.OrdinalIgnoreCase), f);
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Html_lang_and_stylesheet_order_are_unchanged(string path)
    {
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Contains("<html lang=\"en\">", html);
        var tokens = html.IndexOf("/css/tokens", StringComparison.Ordinal);
        var baseCss = html.IndexOf("/css/base", StringComparison.Ordinal);
        var components = html.IndexOf("/css/components", StringComparison.Ordinal);
        Assert.True(tokens >= 0 && tokens < baseCss && baseCss < components);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fonts.googleapis", html, StringComparison.OrdinalIgnoreCase);
    }
}
