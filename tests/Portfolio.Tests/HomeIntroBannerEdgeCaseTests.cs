using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Edge and failure cases for the home intro banner, written against the acceptance criteria on issue #24.</summary>
public sealed partial class HomeIntroBannerEdgeCaseTests : IDisposable
{
    private const string Lead = "Lead line.";
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }

    private static SiteSettings Site(string? summary, string intro = Lead) => new()
    {
        Name = "N",
        Tagline = "T",
        Intro = intro,
        Summary = summary,
    };

    private async Task<(string Main, IContentStore Store)> GetAsync(string path, SiteSettings? site = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            if (site is null)
            {
                return;
            }

            var real = services.BuildServiceProvider().GetRequiredService<IContentStore>();
            services.AddSingleton<IContentStore>(new SwappedSite(real, site));
        }));
        _factories.Add(factory);
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        return (TestSite.Between(html, "<main", "</main>"), factory.Services.GetRequiredService<IContentStore>());
    }

    [Fact]
    public async Task Exactly_one_h1_and_the_intro_is_not_a_heading_with_a_banner()
    {
        var (main, _) = await GetAsync("/", Site("Summary text."));
        var section = TestSite.Between(main, "<section", "</section>");

        Assert.Single(HeadingOne().Matches(main));
        Assert.DoesNotMatch(@"<h[1-6][\s>]", section);
    }

    [Fact]
    public async Task Exactly_one_h1_and_no_heading_in_the_plain_fallback()
    {
        var (main, _) = await GetAsync("/", Site(null));

        Assert.Single(HeadingOne().Matches(main));
        Assert.DoesNotMatch(@"<h[2-6][\s>]", main[..main.IndexOf("<article", StringComparison.Ordinal)]);
    }

    [Fact]
    public async Task Banner_comes_after_the_h1_and_before_the_first_project()
    {
        var (main, store) = await GetAsync("/", Site("Summary text."));

        Assert.NotEmpty(store.Projects);
        var h1 = main.IndexOf("<h1", StringComparison.Ordinal);
        var section = main.IndexOf("<section", StringComparison.Ordinal);
        var article = main.IndexOf("<article", StringComparison.Ordinal);
        Assert.True(h1 < section && section < article, "h1, then banner, then projects");
    }

    [Fact]
    public async Task Fallback_intro_sits_between_h1_and_projects()
    {
        var (main, _) = await GetAsync("/", Site("  ", "Plain intro."));

        var intro = main.IndexOf("Plain intro.", StringComparison.Ordinal);
        Assert.True(main.IndexOf("<h1", StringComparison.Ordinal) < intro && intro < main.IndexOf("<article", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Banner_has_one_section_with_label_lead_and_summary_paragraphs_only()
    {
        var (main, _) = await GetAsync("/", Site("Summary text."));
        var section = TestSite.Between(main, "<section", "</section>");

        Assert.Single(Regex.Matches(main, "<section[\\s>]"));
        Assert.Equal(3, Regex.Count(section, @"<p[\s>]"));
        Assert.Single(Regex.Matches(section, "ABOUT"));
        Assert.DoesNotContain("<a ", section);
        Assert.DoesNotContain("<img", section);
        Assert.DoesNotContain("<button", section);
        Assert.DoesNotContain("mailto:", section);
    }

    [Fact]
    public async Task Summary_is_trimmed_and_shown_verbatim()
    {
        var (main, _) = await GetAsync("/", Site("  \n Spaced   out \"quoted\" summary.\n  "));
        var summary = Regex.Match(main, @"<p class=""intro-banner__summary"">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal("Spaced   out &quot;quoted&quot; summary.", summary);
    }

    [Fact]
    public async Task Markup_in_intro_and_summary_is_encoded_including_script_and_attribute_breaks()
    {
        var (main, _) = await GetAsync("/", Site("<script>alert(1)</script> \"><img src=x>", "<script>x()</script>"));

        Assert.DoesNotContain("<script>alert", main);
        Assert.DoesNotContain("<script>x", main);
        Assert.DoesNotContain("<img src=x", main);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", main);
    }

    [Fact]
    public async Task Non_ascii_content_survives_encoding()
    {
        var (main, _) = await GetAsync("/", Site("Speläntwicklare — café \U0001F3AE"));
        var decoded = WebUtility.HtmlDecode(main);

        Assert.Contains("Speläntwicklare — café \U0001F3AE", decoded);
    }

    [Fact]
    public async Task Cv_page_has_no_banner_section_label_or_summary_class()
    {
        var (main, _) = await GetAsync("/cv", Site("Distinctive summary sentence."));

        Assert.DoesNotContain("ABOUT", main);
        Assert.DoesNotContain("intro-banner", main);
        Assert.DoesNotContain("intro-lead", main);
        Assert.DoesNotContain("Distinctive summary sentence.", main);
    }

    [Fact]
    public async Task Project_list_is_unchanged_by_the_banner()
    {
        var (main, store) = await GetAsync("/", Site("Summary text."));

        Assert.Equal(store.Projects.Count, Regex.Count(main, "<article[\\s>]"));
        Assert.DoesNotContain("/projects/", main);
        foreach (var project in store.Projects)
        {
            Assert.Contains(project.Title, WebUtility.HtmlDecode(main));
        }
    }

    [Fact]
    public void Banner_css_uses_only_defined_tokens_and_no_motion_or_hover()
    {
        var css = RepoPaths.ReadCss("components.css");
        var banner = BannerRules().Matches(css).Select(m => m.Value).ToList();
        var defined = TokenSheet.Parse(RepoPaths.ReadCss("tokens.css")).Root().Keys.ToHashSet();

        Assert.NotEmpty(banner);
        var all = string.Join("\n", banner);
        var used = Regex.Matches(all, @"var\((--[a-z0-9-]+)").Select(m => m.Groups[1].Value).ToList();
        Assert.Contains("--night-2", used);
        Assert.Contains("--shadow-hard", used);
        Assert.Contains("--accent", used);
        Assert.Contains("--border", used);
        Assert.All(used, token => Assert.Contains(token, defined));
        Assert.DoesNotContain("--dusk", all);
        Assert.DoesNotMatch(@"transition|animation|@keyframes|transform|:hover|:focus", all);
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b|rgba?\(|hsla?\(", all);
    }

    [Fact]
    public void Banner_css_limits_the_summary_line_length_to_about_70ch()
    {
        var css = RepoPaths.ReadCss("components.css");
        var rule = Regex.Match(css, @"\.intro-banner__summary\s*\{([^}]*)\}").Groups[1].Value;

        Assert.Matches(@"max-width:\s*70ch", rule);
    }

    [Fact]
    public void Banner_css_does_not_use_pixel_media_queries_or_float_so_it_stacks_on_narrow_screens()
    {
        var all = string.Join("\n", BannerRules().Matches(RepoPaths.ReadCss("components.css")).Select(m => m.Value));

        Assert.DoesNotMatch(@"float:|display:\s*(flex|grid)|position:\s*absolute", all);
    }

    [GeneratedRegex(@"<h1[\s>]")]
    private static partial Regex HeadingOne();

    [GeneratedRegex(@"(?:\.intro-banner[\w_-]*|\.intro-lead)(?:\s*,\s*\.[\w_-]+)*\s*\{[^}]*\}")]
    private static partial Regex BannerRules();

    private sealed class SwappedSite(IContentStore inner, SiteSettings site) : IContentStore
    {
        public IReadOnlyList<Project> Projects => inner.Projects;

        public CvProfile Cv => inner.Cv;

        public SiteSettings Site => site;

        public Project? GetProject(string slug) => inner.GetProject(slug);
    }
}
