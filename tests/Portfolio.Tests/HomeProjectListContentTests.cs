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

    private static void AddProject(string root, string folder, string title, string roles = "[programmer]", string extra = "", string coverAlt = "a")
    {
        var dir = Path.Combine(root, "projects", folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "index.md"),
            $"---\ntitle: \"{title}\"\nslug: {folder}\ntagline: t\nroles: {roles}\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: \"{coverAlt}\"\n{extra}\n---\nBody\n");
        File.WriteAllText(Path.Combine(dir, "cover.webp"), "x");
    }

    private static List<string> Headings(string main) =>
        Regex.Matches(main, @"<h([23])(?![^>]*__heading)[^>]*>(.*?)</h\1>", RegexOptions.Singleline)
            .Select(m => WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<[^>]+>", "").Trim())).ToList();

    private static int Cards(string main) => Regex.Count(main, @"<article class=""project-card""");

    private static int Capsules(string main) => Regex.Count(main, @"<article class=""project-capsule""");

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

        // The expected sequence follows the documented rule, not just whatever the loader returned; mini projects come after the grid.
        var expected = loaded.OrderBy(p => p.Size == ProjectSize.Mini)
            .ThenByDescending(p => p.Featured)
            .ThenBy(p => p.Order ?? int.MaxValue)
            .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
            .Select(p => p.Title).ToList();
        Assert.Equal(expected, Headings(main));
    }

    // --- fixture content ---

    [Fact]
    public async Task Html_special_characters_in_titles_roles_tags_and_alt_are_encoded()
    {
        var root = NewRoot();
        AddProject(root, "xss", "<script>alert(1)</script> & \\\"Co\\\"", roles: "[\"<b>Lead</b>\", \"R&D\"]",
            extra: "tags: [\"<i>t</i>\", \"a&b\"]", coverAlt: "<img src=x onerror=alert(1)> \\\"q\\\"");
        AddProject(root, "xss-mini", "<u>Mini</u>", extra: "size: mini\ntags: [\"<s>x</s>\"]");

        var (status, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.DoesNotContain("<script", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img src=x", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<i>", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<u>", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<s>", main, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", main);
        Assert.Contains("&lt;b&gt;Lead", main);
        Assert.Equal(["<script>alert(1)</script> & \"Co\"", "<u>Mini</u>"], Headings(main));
        var img = Regex.Match(main, @"<img\s([^>]*)>").Groups[1].Value;
        Assert.Equal("<img src=x onerror=alert(1)> \"q\"", WebUtility.HtmlDecode(TestSite.Attr(img, "alt")));
    }

    [Fact]
    public async Task Only_mini_projects_render_capsules_and_no_grid()
    {
        var root = NewRoot();
        AddProject(root, "m1", "Mini One", extra: "size: mini\ntags: [a, b, c, d]");

        var (status, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(0, Cards(main));
        Assert.DoesNotContain("project-grid", main);
        Assert.Equal(1, Capsules(main));
        Assert.Contains("<li class=\"tag\">a</li><li class=\"tag\">b</li><li class=\"tag\">c</li>", Regex.Replace(main, @">\s+<", "><"));
        Assert.DoesNotContain("<li class=\"tag\">d</li>", Regex.Replace(main, @">\s+<", "><"));
    }

    [Fact]
    public async Task Only_full_projects_render_the_grid_and_no_capsule_section()
    {
        var root = NewRoot();
        AddProject(root, "f1", "Full One");

        var (_, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(1, Cards(main));
        Assert.DoesNotContain("project-capsules", main);
        Assert.DoesNotContain("<h3", main);
    }

    [Fact]
    public async Task Mini_project_with_a_cover_set_never_renders_an_image_or_requests_it()
    {
        var root = NewRoot();
        AddProject(root, "m1", "Mini One", extra: "size: mini");

        var (_, main) = await GetHomeAsync(Factory(root));

        Assert.Equal(1, Capsules(main));
        Assert.DoesNotContain("<img", main);
        Assert.DoesNotContain("cover.webp", main);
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
    public async Task Project_without_roles_or_tags_renders_no_empty_list_or_label()
    {
        var (status, main) = await GetHomeAsync(FactoryWithProjects(p => p with { Roles = [], Tags = [], Links = [] }));

        Assert.Equal(HttpStatusCode.OK, status);
        // Skip the intro/filter markup: only the project cards are checked for stray lists and labels.
        var projects = main[main.IndexOf("<article", StringComparison.Ordinal)..];
        Assert.Equal("Bare Project", Assert.Single(Headings(main)));
        Assert.DoesNotContain("Roles", projects);
        Assert.DoesNotContain("<ul", projects);
        Assert.DoesNotContain("<li", projects);
        Assert.Single(TestSite.Anchor().Matches(projects));
    }

    [Fact]
    public async Task Project_with_roles_but_no_tags_has_roles_and_no_tag_list()
    {
        var (_, main) = await GetHomeAsync(FactoryWithProjects(p => p with { Roles = ["Programmer", "Designer"], Tags = [] }));

        Assert.Contains("project-card__roles", main);
        Assert.Contains("Programmer", main);
        Assert.DoesNotContain("project-card__tags", main);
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
        Assert.DoesNotContain("project-grid", main);
        Assert.DoesNotContain("project-capsules", main);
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
