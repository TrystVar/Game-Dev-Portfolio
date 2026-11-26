using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>
/// Adding, removing or drafting a project folder changes the site with no code change.
/// Content is loaded at startup, so each state gets a fresh host (a restart or redeploy).
/// </summary>
public sealed class ProjectFolderDiscoveryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-discover-" + Guid.NewGuid().ToString("N"));
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public ProjectFolderDiscoveryTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }

        Directory.Delete(_root, recursive: true);
    }

    private void AddProject(string folder, string slug, bool draft = false)
    {
        var dir = Path.Combine(_root, "projects", folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.png\ncoverAlt: a\ndraft: {(draft ? "true" : "false")}\n---\nBody\n");
        File.WriteAllBytes(Path.Combine(dir, "cover.png"), [0x89, 0x50, 0x4E, 0x47, 1]);
    }

    private void RemoveProject(string folder) => Directory.Delete(Path.Combine(_root, "projects", folder), recursive: true);

    /// <summary>Starts a fresh host over the current folder state and reads what it serves.</summary>
    private async Task<(IReadOnlyList<string> Slugs, HttpStatusCode Media, HttpStatusCode Home)> Restart(string mediaUrl)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
        _factories.Add(factory);
        using var client = factory.CreateClient();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var media = (await client.GetAsync(mediaUrl)).StatusCode;
        var home = (await client.GetAsync("/")).StatusCode;
        return ([.. store.Projects.Select(p => p.Slug)], media, home);
    }

    [Fact]
    public async Task Adding_a_folder_makes_the_project_appear_and_removing_it_makes_it_disappear()
    {
        var before = await Restart("/media/fixture/cover.png");
        Assert.DoesNotContain("fixture", before.Slugs);
        Assert.Equal(HttpStatusCode.NotFound, before.Media);

        AddProject("fixture", "fixture");
        var added = await Restart("/media/fixture/cover.png");
        Assert.Contains("fixture", added.Slugs);
        Assert.Equal(HttpStatusCode.OK, added.Media);
        Assert.Equal(HttpStatusCode.OK, added.Home);

        RemoveProject("fixture");
        var removed = await Restart("/media/fixture/cover.png");
        Assert.DoesNotContain("fixture", removed.Slugs);
        Assert.Equal(HttpStatusCode.NotFound, removed.Media);
        Assert.Equal(HttpStatusCode.OK, removed.Home);
    }

    [Fact]
    public void The_added_project_is_retrievable_by_slug_from_the_store()
    {
        AddProject("fixture", "fixture");
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
        _factories.Add(factory);
        using var client = factory.CreateClient();
        var store = factory.Services.GetRequiredService<IContentStore>();

        Assert.Equal("fixture", store.GetProject("fixture")?.Title);
        Assert.Null(store.GetProject("other"));
    }

    [Fact]
    public async Task A_draft_folder_does_not_appear()
    {
        AddProject("kept", "kept");
        AddProject("wip", "wip", draft: true);

        var state = await Restart("/media/wip/cover.png");

        Assert.Equal(["kept"], state.Slugs);
        Assert.Equal(HttpStatusCode.NotFound, state.Media);
    }

    [Fact]
    public async Task An_underscore_prefixed_folder_does_not_appear()
    {
        AddProject("kept", "kept");
        AddProject("_template", "_template");

        var state = await Restart("/media/_template/cover.png");

        Assert.Equal(["kept"], state.Slugs);
        Assert.Equal(HttpStatusCode.NotFound, state.Media);
    }

    [Fact]
    public async Task Setting_draft_true_on_an_existing_folder_hides_it_and_clearing_it_restores_it()
    {
        AddProject("fixture", "fixture");
        var visible = await Restart("/media/fixture/cover.png");
        Assert.Contains("fixture", visible.Slugs);
        Assert.Equal(HttpStatusCode.OK, visible.Media);

        AddProject("fixture", "fixture", draft: true);
        var hidden = await Restart("/media/fixture/cover.png");
        Assert.DoesNotContain("fixture", hidden.Slugs);
        Assert.Equal(HttpStatusCode.NotFound, hidden.Media);

        AddProject("fixture", "fixture");
        var restored = await Restart("/media/fixture/cover.png");
        Assert.Contains("fixture", restored.Slugs);
        Assert.Equal(HttpStatusCode.OK, restored.Media);
    }
}
