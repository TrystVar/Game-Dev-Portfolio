using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Home page project list against the real content folder and against fixture content.</summary>
public sealed class HomeProjectListContentTests : IDisposable
{
    private static readonly string ContentDir = Path.Combine(RepoPaths.Root, "content");

    private readonly List<string> _temps = [];
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }

        foreach (var dir in _temps)
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private WebApplicationFactory<Program> Factory(string? root = null, Action<IServiceCollection>? services = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            if (root is not null)
            {
                b.UseSetting("Content:Root", root);
            }

            if (services is not null)
            {
                b.ConfigureServices(services);
            }
        });
        _factories.Add(factory);
        return factory;
    }

    private static async Task<(HttpStatusCode Status, string Main)> GetHomeAsync(WebApplicationFactory<Program> factory)
    {
        var response = await factory.CreateClient().GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, TestSite.Between(html, "<main", "</main>"));
    }

    private string NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "portfolio-home-" + Guid.NewGuid().ToString("N"));
        _temps.Add(root);
        Directory.CreateDirectory(Path.Combine(root, "projects"));
        File.WriteAllText(Path.Combine(root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(root, "cv.yml"), "experience: []\n");
        return root;
    }

    private static void AddProject(string root, string folder, string title, string roles = "[programmer]", string extra = "")
    {
        var dir = Path.Combine(root, "projects", folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "index.md"),
            $"---\ntitle: \"{title}\"\nslug: {folder}\ntagline: t\nroles: {roles}\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\n{extra}\n---\nBody\n");
        File.WriteAllText(Path.Combine(dir, "cover.webp"), "x");
    }

    private static List<string> Headings(string main) =>
        Regex.Matches(main, @"<h2[^>]*>(.*?)</h2>", RegexOptions.Singleline)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Trim())).ToList();

    // --- real content ---

    [Fact]
    public async Task Real_content_lists_every_non_draft_project_and_not_the_draft_thesis()
    {
        var projectsDir = Path.Combine(ContentDir, "projects");
        var folders = Directory.GetDirectories(projectsDir).Select(Path.GetFileName).Where(f => !f!.StartsWith('_')).ToList();
        var drafts = folders.Where(f => File.ReadLines(Path.Combine(projectsDir, f!, "index.md"))
            .Any(l => l.Trim().Equals("draft: true", StringComparison.OrdinalIgnoreCase))).ToList();
        Assert.Contains("thesis", drafts);

        var loaded = ContentLoader.Load(ContentDir).Store.Projects;
        Assert.Equal(folders.Count - drafts.Count, loaded.Count);

        var (status, main) = await GetHomeAsync(Factory(ContentDir));
        var headings = Headings(main);

        Assert.Equal(HttpStatusCode.OK, status);
        foreach (var project in loaded)
        {
            Assert.Contains(project.Title, headings);
        }

        Assert.Equal(loaded.Count, headings.Count);
        Assert.DoesNotContain(headings, h => h.Contains("Thesis", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("TBD", main);
    }

    [Fact]
    public async Task Real_content_card_order_matches_the_loader_featured_then_order_then_title()
    {
        var loaded = ContentLoader.Load(ContentDir).Store.Projects;
        var (_, main) = await GetHomeAsync(Factory(ContentDir));

        Assert.Equal(loaded.Select(p => p.Title).ToList(), Headings(main));

        // The expected sequence follows the documented rule, not just whatever the loader returned.
        var expected = loaded.OrderByDescending(p => p.Featured)
            .ThenBy(p => p.Order ?? int.MaxValue)
            .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
            .Select(p => p.Title).ToList();
        Assert.Equal(expected, Headings(main));
    }

    // --- fixture content ---

    [Fact]
    public async Task Html_special_characters_in_titles_roles_and_labels_are_encoded()
    {
        var root = NewRoot();
        AddProject(root, "xss", "<script>alert(1)</script> & \\\"Co\\\"", roles: "[\"<b>Lead</b>\", \"R&D\"]",
            extra: "links:\n  - label: \"<img src=x onerror=alert(1)> & more\"\n    url: https://example.com/?a=1&b=2\n    kind: itch");

        var (status, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.DoesNotContain("<script", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onerror=alert(1)>", main);
        Assert.Contains("&lt;script&gt;", main);
        Assert.Contains("&lt;img", main);
        Assert.Contains("&lt;b&gt;Lead", main);
        Assert.Equal("<script>alert(1)</script> & \"Co\"", Assert.Single(Headings(main)));
        var anchor = Assert.Single(TestSite.Anchor().Matches(main));
        Assert.Equal("<img src=x onerror=alert(1)> & more", WebUtility.HtmlDecode(Regex.Replace(anchor.Groups[2].Value, "<span class=\"visually-hidden\">.*?</span>", "")));
        Assert.Equal("https://example.com/?a=1&b=2", WebUtility.HtmlDecode(TestSite.Attr(anchor.Groups[1].Value, "href")));
        Assert.DoesNotMatch(@"href=""[^""]*&b=2", main);
    }

    private sealed class SwappedProjects(IContentStore inner, IReadOnlyList<Project> projects) : IContentStore
    {
        public IReadOnlyList<Project> Projects { get; } = projects;

        public CvProfile Cv => inner.Cv;

        public SiteSettings Site => inner.Site;

        public Project? GetProject(string slug) => Projects.FirstOrDefault(p => p.Slug == slug);
    }

    private WebApplicationFactory<Program> FactoryWithProjects(Func<Project, Project> change)
    {
        var root = NewRoot();
        AddProject(root, "bare", "Bare Project");
        return Factory(root, services =>
        {
            var real = ContentStartup.LoadOrThrow(root);
            var changed = real.Projects.Select(change).ToList();
            services.AddSingleton<IContentStore>(new SwappedProjects(real, changed));
        });
    }

    [Fact]
    public async Task Project_without_roles_or_links_has_no_empty_roles_line_or_list()
    {
        var (status, main) = await GetHomeAsync(FactoryWithProjects(p => p with { Roles = [], Links = [] }));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Bare Project", Assert.Single(Headings(main)));
        Assert.DoesNotContain("Roles", main);
        Assert.DoesNotContain("<ul", main);
        Assert.DoesNotContain("<li", main);
        Assert.Empty(TestSite.Anchor().Matches(main));
    }

    [Fact]
    public async Task Project_with_roles_but_no_links_has_roles_and_no_list()
    {
        var (_, main) = await GetHomeAsync(FactoryWithProjects(p => p with { Roles = ["Programmer", "Designer"], Links = [] }));

        Assert.Contains("Roles: Programmer, Designer", main);
        Assert.DoesNotContain("<ul", main);
    }

    [Fact]
    public async Task Empty_content_store_renders_h1_with_no_cards_and_status_200()
    {
        var root = NewRoot();

        var (status, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Single(Regex.Matches(main, @"<h1[\s>]"));
        Assert.DoesNotContain("<article", main);
        Assert.DoesNotContain("<h2", main);
        Assert.DoesNotContain("<ul", main);
        Assert.DoesNotContain("Roles", main);
    }

    [Fact]
    public async Task Draft_fixture_project_is_not_rendered_while_visible_one_is()
    {
        var root = NewRoot();
        AddProject(root, "shown", "Shown Game");
        AddProject(root, "hidden", "Hidden Game", extra: "draft: true");

        var (_, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(["Shown Game"], Headings(main));
        Assert.DoesNotContain("Hidden Game", main);
    }
}
