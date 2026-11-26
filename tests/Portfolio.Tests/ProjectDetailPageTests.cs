using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Repository;
using static Portfolio.Tests.DetailPageHarness;

namespace Portfolio.Tests;

/// <summary>Issue #27 sub-task B: the project detail page skeleton (happy paths, routing, real content).</summary>
public sealed class ProjectDetailPageTests : IDisposable
{
    private readonly DetailPageHarness _site = new();

    public void Dispose() => _site.Dispose();

    [Fact]
    public async Task Visible_project_renders_title_tagline_single_h1_and_back_link()
    {
        var (html, main) = await _site.PageAsync(Make());

        Assert.Equal(1, H1Count(main));
        Assert.Matches(@"<h1[^>]*>\s*Demo Game\s*</h1>", main);
        Assert.Contains("A tagline", main);
        Assert.Contains("<title>Demo Game - ", html);
        Assert.Matches(@"<a [^>]*href=""/""[^>]*>[^<]*Back to projects", main);
    }

    [Fact]
    public async Task Facts_show_roles_team_engine_context_year_type_and_tags()
    {
        var (_, main) = await _site.PageAsync(Make());

        foreach (var expected in new[] { "Design", "Programming", "4 people", "Unity", "Course", "2025", "Team", "puzzle", "2d", "Shipped in a week" })
        {
            Assert.Contains(expected, main);
        }
    }

    [Fact]
    public async Task Solo_team_reads_Solo()
    {
        var (_, main) = await _site.PageAsync(Make(team: "solo"));

        Assert.Contains("Solo", main);
        Assert.DoesNotContain("people", main);
    }

    [Fact]
    public async Task Missing_optional_values_are_omitted_and_never_print_null()
    {
        var bare = Make() with { Year = null, Tags = [], Highlights = [], Roles = [], Engine = "", Context = " " };
        var (_, main) = await _site.PageAsync(bare);

        Assert.DoesNotContain("null", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Highlights", main);
        Assert.DoesNotContain("<ul", main);
        Assert.DoesNotContain("Year", main);
        Assert.DoesNotContain("Engine", main);
        Assert.DoesNotContain("Roles", main);
    }

    [Fact]
    public async Task Write_up_and_learned_render_as_markdown_with_h2_for_learned()
    {
        var body = "Intro **bold** text.\n\n## What I learned\n\nScoping matters.\n";
        var (_, main) = await _site.PageAsync(Make(body: body));

        Assert.Contains("<strong>bold</strong>", main);
        Assert.Matches(@"<h2[^>]*>\s*What I learned\s*</h2>", main);
        Assert.Contains("Scoping matters.", main);
        Assert.True(main.IndexOf("Intro", StringComparison.Ordinal) < main.IndexOf("What I learned", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Empty_body_omits_write_up_and_learned_sections()
    {
        var (_, main) = await _site.PageAsync(Make(body: "  \n"));

        Assert.DoesNotContain("What I learned", main);
        Assert.DoesNotContain("class=\"prose\"", main);
        Assert.DoesNotContain("learned-heading", main);
    }

    [Fact]
    public async Task Body_without_learned_heading_omits_that_section()
    {
        var (_, main) = await _site.PageAsync(Make(body: "Just a write-up."));

        Assert.Contains("Just a write-up.", main);
        Assert.DoesNotContain("What I learned", main);
    }

    [Theory]
    [InlineData("/projects/nope")]
    [InlineData("/projects/Demo")]
    [InlineData("/projects/DEMO")]
    [InlineData("/projects/de%20mo")]
    [InlineData("/projects/demo%2F")]
    [InlineData("/projects/..%2Fdemo")]
    [InlineData("/projects/demo/extra")]
    [InlineData("/projects")]
    public async Task Unknown_or_odd_urls_return_404(string path)
    {
        var response = await _site.ClientWith(Make()).GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Trailing_slash_serves_the_page()
    {
        var response = await _site.ClientWith(Make()).GetAsync("/projects/demo/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/projects/thesis")] // a draft in the real content; the store never contains drafts
    [InlineData("/projects/_template")]
    public async Task Real_site_draft_and_template_slugs_return_404(string path)
    {
        var response = await _site.RealFactory().CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Every_card_and_capsule_link_on_home_returns_200()
    {
        var client = _site.RealFactory().CreateClient();
        var home = await client.GetStringAsync("/");

        var hrefs = Regex.Matches(home, @"class=""project-(?:card|capsule)__link""[^>]*href=""([^""]+)""")
            .Select(m => m.Groups[1].Value)
            .ToList();
        Assert.NotEmpty(hrefs);
        foreach (var href in hrefs)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(href)).StatusCode);
        }
    }

    [Fact]
    public async Task Every_visible_real_project_renders_with_one_h1_its_title_and_no_junk()
    {
        var factory = _site.RealFactory();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var client = factory.CreateClient();

        Assert.NotEmpty(store.Projects);
        foreach (var project in store.Projects)
        {
            var response = await client.GetAsync("/projects/" + project.Slug);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            var main = TestSite.Between(html, "<main", "</main>");

            Assert.True(H1Count(main) == 1, $"{project.Slug}: h1 count {H1Count(main)}");
            Assert.Contains($"<title>{project.Title}", WebUtility.HtmlDecode(html));
            Assert.DoesNotContain("null", main, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("undefined", main, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotMatch(@"<(h2|li|dd|p)[^>]*>\s*</\1>", main);
            Assert.DoesNotContain("<script", main, StringComparison.OrdinalIgnoreCase);
        }
    }
}
