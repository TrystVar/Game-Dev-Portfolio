using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Acceptance criteria of issue #13 (design tokens), beyond the developer's own tests.</summary>
public partial class TokensCssCriteriaTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] PaletteNames = ["--night", "--night-2", "--dusk", "--moss", "--bone", "--mist", "--accent"];

    private static readonly string[] RequiredSemantic =
    [
        "--bg", "--surface", "--text", "--text-muted", "--border", "--link", "--focus-ring", "--on-accent", "--shadow-hard",
    ];

    public static TheoryData<string> Themes => [.. TokenSheet.Themes];

    public static TheoryData<string, string, string, double> ContrastPairs()
    {
        var data = new TheoryData<string, string, string, double>();
        foreach (var theme in TokenSheet.Themes)
        {
            data.Add(theme, "--text", "--bg", 4.5);
            data.Add(theme, "--text", "--surface", 4.5);
            data.Add(theme, "--text", "--surface-raised", 4.5);
            data.Add(theme, "--text-muted", "--bg", 4.5);
            data.Add(theme, "--text-muted", "--surface", 4.5);
            data.Add(theme, "--text-muted", "--surface-raised", 4.5);
            data.Add(theme, "--link", "--bg", 4.5);
            data.Add(theme, "--link", "--surface", 4.5);
            data.Add(theme, "--link", "--surface-raised", 4.5);
            data.Add(theme, "--on-accent", "--accent-fill", 4.5);
            data.Add(theme, "--focus-ring", "--bg", 3.0);
            data.Add(theme, "--focus-ring", "--surface", 3.0);
            data.Add(theme, "--border-strong", "--bg", 3.0);
        }

        return data;
    }

    [Fact]
    public async Task Tokens_css_is_served_with_content()
    {
        var response = await factory.CreateClient().GetAsync("/css/tokens.css");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("--night", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/css/does-not-exist.css")]
    [InlineData("/css/tokens.css.map")]
    [InlineData("/css/Tokens.CSS.missing")]
    public async Task Unknown_css_path_returns_404(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Home_page_link_is_a_cache_busted_stylesheet_in_head()
    {
        var html = await factory.CreateClient().GetStringAsync("/");

        var head = html[..html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase)];
        // asp-append-version surfaces as ?v=hash, or as a fingerprinted file name when static web assets are mapped.
        Assert.Matches(@"<link rel=""stylesheet"" href=""/css/tokens(\.[A-Za-z0-9]+\.css|\.css\?v=[^""]+)""", head);
    }

    [Fact]
    public async Task Versioned_stylesheet_url_from_home_page_is_served()
    {
        var client = factory.CreateClient();
        var html = await client.GetStringAsync("/");
        var href = Regex.Match(html, @"href=""(/css/tokens[^""]*\.css[^""]*)""").Groups[1].Value;

        var response = await client.GetAsync(System.Net.WebUtility.HtmlDecode(href));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Tokens_css_parses_with_balanced_braces()
    {
        var css = await GetCssAsync();

        var sheet = TokenSheet.Parse(css);

        Assert.Equal(css.Count(c => c == '{'), css.Count(c => c == '}'));
        Assert.NotEmpty(sheet.Rules);
    }

    [Theory]
    [MemberData(nameof(PaletteData))]
    public async Task Palette_token_has_exact_approved_value_on_root(string name, string hex)
    {
        var sheet = await GetSheetAsync();

        Assert.Equal(hex, sheet.Own(TokenSheet.Dark)[name].ToLowerInvariant());
    }

    public static TheoryData<string, string> PaletteData => new()
    {
        { "--night", "#171a24" },
        { "--night-2", "#1d2030" },
        { "--dusk", "#4f485e" },
        { "--moss", "#6f8b6c" },
        { "--bone", "#bebc99" },
        { "--mist", "#95919e" },
        { "--accent", "#9bbc0f" },
    };

    [Theory]
    [InlineData(TokenSheet.LightExplicit)]
    [InlineData(TokenSheet.LightMedia)]
    public async Task Light_blocks_do_not_redefine_approved_palette(string theme)
    {
        var sheet = await GetSheetAsync();

        Assert.Empty(sheet.Own(theme).Keys.Intersect(PaletteNames));
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public async Task Required_semantic_tokens_are_defined_in_every_theme(string theme)
    {
        var effective = (await GetSheetAsync()).Effective(theme);

        Assert.All(RequiredSemantic, name => Assert.True(effective.ContainsKey(name), $"{name} missing in {theme}"));
    }

    [Theory]
    [InlineData(TokenSheet.LightExplicit)]
    [InlineData(TokenSheet.LightMedia)]
    public async Task Light_block_overrides_every_dark_semantic_alias(string theme)
    {
        // Dark semantic tokens are aliases (value is exactly var(--x)). A token missing from light would silently inherit dark.
        var sheet = await GetSheetAsync();
        var aliases = sheet.Own(TokenSheet.Dark)
            .Where(kv => Regex.IsMatch(kv.Value, @"^var\(--[\w-]+\)$"))
            .Select(kv => kv.Key)
            .ToList();

        var missing = aliases.Except(sheet.Own(theme).Keys).ToList();

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData(TokenSheet.LightExplicit)]
    [InlineData(TokenSheet.LightMedia)]
    public async Task Light_block_defines_nothing_dark_does_not(string theme)
    {
        var sheet = await GetSheetAsync();

        Assert.Empty(sheet.Own(theme).Keys.Except(sheet.Own(TokenSheet.Dark).Keys));
    }

    [Fact]
    public async Task Light_explicit_and_light_media_blocks_are_identical()
    {
        var sheet = await GetSheetAsync();

        var explicitBlock = sheet.Own(TokenSheet.LightExplicit).OrderBy(kv => kv.Key).ToList();
        var mediaBlock = sheet.Own(TokenSheet.LightMedia).OrderBy(kv => kv.Key).ToList();

        Assert.NotEmpty(explicitBlock);
        Assert.Equal(explicitBlock, mediaBlock);
    }

    [Fact]
    public async Task Every_var_reference_is_defined()
    {
        var css = await GetCssAsync();
        var sheet = TokenSheet.Parse(css);
        var declared = sheet.AllDeclaredNames().ToHashSet();

        var undefinedNames = VarReference().Matches(sheet.Source)
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .Except(declared)
            .ToList();

        Assert.Empty(undefinedNames);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public async Task Every_var_reference_resolves_in_every_theme(string theme)
    {
        var sheet = await GetSheetAsync();
        var effective = sheet.Effective(theme);

        var unresolved = new List<string>();
        foreach (var (name, value) in effective)
        {
            foreach (Match m in VarReference().Matches(value))
            {
                if (!effective.ContainsKey(m.Groups[1].Value))
                {
                    unresolved.Add($"{name} -> {m.Groups[1].Value}");
                }
            }
        }

        Assert.Empty(unresolved);
    }

    [Fact]
    public async Task Every_declaration_is_a_custom_property_and_every_selector_targets_root()
    {
        // Criterion 6: no layout or component styles in tokens.css.
        var sheet = await GetSheetAsync();

        Assert.All(sheet.Rules, rule => Assert.StartsWith(":root", rule.Selector));
        Assert.All(sheet.Rules.SelectMany(r => r.Declarations), d => Assert.StartsWith("--", d.Key));
    }

    [Fact]
    public async Task Tokens_css_has_no_font_face_or_imports_or_urls()
    {
        var css = await GetCssAsync();

        Assert.DoesNotContain("@font-face", css, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@import", css, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("url(", css, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void No_font_files_are_shipped()
    {
        var fontExtensions = new[] { ".woff", ".woff2", ".ttf", ".otf", ".eot" };
        var wwwroot = Path.Combine(RepoPaths.WebRoot, "wwwroot");

        var fonts = Directory.EnumerateFiles(wwwroot, "*", SearchOption.AllDirectories)
            .Where(f => fontExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));

        Assert.Empty(fonts);
    }

    [Fact]
    public async Task Reduced_motion_block_zeroes_the_transition_token()
    {
        var sheet = await GetSheetAsync();

        var rule = Assert.Single(sheet.Rules, r => r.Context == "@media (prefers-reduced-motion: reduce)");
        Assert.Equal(":root", rule.Selector);
        Assert.Contains(rule.Declarations, d => d.Key == "--transition-step" && d.Value == "0s");
    }

    [Fact]
    public async Task Scales_and_font_tokens_exist_with_fallbacks()
    {
        var root = (await GetSheetAsync()).Own(TokenSheet.Dark);

        Assert.Equal("2px", root["--border-width"]);
        Assert.Contains("--dither-size", root.Keys);
        Assert.StartsWith("\"Source Serif 4\",", root["--font-heading"]);
        Assert.EndsWith("serif", root["--font-heading"]);
        Assert.StartsWith("system-ui", root["--font-body"]);
        Assert.EndsWith("sans-serif", root["--font-body"]);
        Assert.StartsWith("\"Silkscreen\",", root["--font-label"]);
        Assert.EndsWith("monospace", root["--font-label"]);
        Assert.Contains(root.Keys, k => k.StartsWith("--space-", StringComparison.Ordinal));
        Assert.Contains(root.Keys, k => k.StartsWith("--text-", StringComparison.Ordinal) && root[k].EndsWith("rem", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Spacing_scale_is_strictly_increasing()
    {
        var root = (await GetSheetAsync()).Own(TokenSheet.Dark);

        var values = root.Where(kv => kv.Key.StartsWith("--space-", StringComparison.Ordinal))
            .OrderBy(kv => int.Parse(kv.Key["--space-".Length..], System.Globalization.CultureInfo.InvariantCulture))
            .Select(kv => double.Parse(kv.Value.Replace("rem", string.Empty), System.Globalization.CultureInfo.InvariantCulture))
            .ToList();

        Assert.Equal(values.Order().Distinct().ToList(), values);
    }

    [Theory]
    [MemberData(nameof(ContrastPairs))]
    public async Task Documented_pair_meets_wcag_contrast(string theme, string foreground, string background, double minimum)
    {
        var sheet = await GetSheetAsync();

        var ratio = Wcag.Contrast(sheet.Resolve(theme, foreground), sheet.Resolve(theme, background));

        Assert.True(ratio >= minimum, $"{theme}: {foreground} on {background} is {ratio:0.00}:1, needs {minimum}:1");
    }

    [Fact]
    public async Task Contrast_helper_matches_known_ratios()
    {
        var sheet = await GetSheetAsync();

        // Figures recorded in the issue #13 criteria comment.
        Assert.Equal(8.96, Wcag.Contrast(sheet.Resolve(TokenSheet.Dark, "--bone"), sheet.Resolve(TokenSheet.Dark, "--night")), 2);
        Assert.Equal(21.0, Wcag.Contrast("#000000", "#ffffff"), 2);
    }

    [Fact]
    public void Hex_and_functional_colours_appear_only_in_tokens_css()
    {
        var offenders = new List<string>();
        var roots = new[] { Path.Combine(RepoPaths.WebRoot, "wwwroot"), Path.Combine(RepoPaths.WebRoot, "Pages") };
        var extensions = new[] { ".css", ".cshtml", ".js", ".mjs", ".html", ".svg" };

        foreach (var root in roots)
        {
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (!extensions.Contains(Path.GetExtension(file).ToLowerInvariant())
                    || Path.GetFileName(file) == "tokens.css")
                {
                    continue;
                }

                var text = File.ReadAllText(file);
                if (HexColour().IsMatch(text) || FunctionalColour().IsMatch(text))
                {
                    offenders.Add(Path.GetRelativePath(RepoPaths.Root, file));
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("&#169;", false)]
    [InlineData("#main", false)]
    [InlineData("#add(x) {", false)]
    [InlineData("#add = 1;", false)]
    [InlineData("this.#add", false)]
    [InlineData("#9bbc0f", true)]
    [InlineData("color: #abc", true)]
    public void Hex_pattern_flags_colours_but_not_entities_or_ids(string text, bool flagged) =>
        Assert.Equal(flagged, HexColour().IsMatch(text));

    [Theory]
    [InlineData("color: light-dark(a, b)", true)]
    [InlineData("color: color-mix(in srgb, a, b)", true)]
    [InlineData("color: var(--text)", false)]
    public void Functional_pattern_flags_colour_functions(string text, bool flagged) =>
        Assert.Equal(flagged, FunctionalColour().IsMatch(text));

    private async Task<string> GetCssAsync() =>
        await factory.CreateClient().GetStringAsync("/css/tokens.css");

    private async Task<TokenSheet> GetSheetAsync() => TokenSheet.Parse(await GetCssAsync());

    [GeneratedRegex(@"var\(\s*(--[\w-]+)")]
    private static partial Regex VarReference();

    [GeneratedRegex(@"(?<![&\w.])#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})\b(?!\s*[=(])")]
    private static partial Regex HexColour();

    [GeneratedRegex(@"\b(?:rgba?|hsla?|hwb|oklch|oklab|lab|lch|light-dark|color-mix)\(", RegexOptions.IgnoreCase)]
    private static partial Regex FunctionalColour();
}
