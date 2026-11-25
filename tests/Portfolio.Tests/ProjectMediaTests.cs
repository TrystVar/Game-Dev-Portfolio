using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Project media is served under /media/&lt;slug&gt;/ from the configured content folder, and nothing else is.</summary>
public sealed class ProjectMediaTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-media-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    public ProjectMediaTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
        File.WriteAllText(Path.Combine(_root, "secret.png"), "outside projects");
    }

    private readonly List<WebApplicationFactory<Program>> _factories = [];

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
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\ndraft: {(draft ? "true" : "false")}\n---\nBody\n");
        File.WriteAllBytes(Path.Combine(dir, "cover.png"), _png);
        File.WriteAllBytes(Path.Combine(dir, "clip.mp4"), _png);
        File.WriteAllBytes(Path.Combine(dir, "sub", "shot.webp"), _png);
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "private notes");
        File.WriteAllBytes(Path.Combine(dir, ".hidden.png"), _png);
    }

    private WebApplicationFactory<Program> CreateFactory(string contentRoot)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", contentRoot));
        _factories.Add(factory);
        return factory;
    }

    private HttpClient Client()
    {
        return CreateFactory(_root).CreateClient();
    }

    [Theory]
    [InlineData("/media/alpha/cover.png", "image/png")]
    [InlineData("/media/alpha/clip.mp4", "video/mp4")]
    [InlineData("/media/alpha/sub/shot.webp", "image/webp")]
    public async Task Serves_media_files_with_type_and_long_cache(string url, string contentType)
    {
        AddProject("alpha", "alpha");

        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        var cache = response.Headers.CacheControl;
        Assert.True(cache?.Public);
        Assert.True(cache?.MaxAge >= TimeSpan.FromDays(7));
    }

    [Fact]
    public async Task Served_bytes_match_the_file()
    {
        AddProject("alpha", "alpha");

        var bytes = await Client().GetByteArrayAsync("/media/alpha/cover.png");

        Assert.Equal(_png, bytes);
    }

    [Theory]
    [InlineData("/media/alpha/index.md")]
    [InlineData("/media/alpha/notes.txt")]
    [InlineData("/media/alpha/.hidden.png")]
    [InlineData("/media/alpha/missing.png")]
    [InlineData("/media/alpha/")]
    [InlineData("/media/alpha")]
    [InlineData("/media/")]
    [InlineData("/media/nope/cover.png")]
    [InlineData("/media/_template/cover.png")]
    public async Task Does_not_serve_non_media_hidden_or_unknown_paths(string url)
    {
        AddProject("alpha", "alpha");
        AddProject("_template", "_template");

        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/media/../secret.png")]
    [InlineData("/media/alpha/../../secret.png")]
    [InlineData("/media/alpha/%2e%2e/%2e%2e/secret.png")]
    [InlineData("/media/%2e%2e/secret.png")]
    [InlineData("/media/alpha/..%2f..%2fsecret.png")]
    [InlineData("/media/alpha/..%5c..%5csecret.png")]
    [InlineData("/media/alpha/%252e%252e/secret.png")]
    public async Task Path_traversal_never_reaches_files_outside_the_project(string url)
    {
        AddProject("alpha", "alpha");

        // HttpClient may normalise "../" before sending; either way nothing outside the project is served.
        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Does_not_serve_media_of_draft_projects()
    {
        AddProject("hidden", "hidden", draft: true);

        var response = await Client().GetAsync("/media/hidden/cover.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Does_not_serve_a_draft_folder_through_the_slug_of_a_published_project_in_another_folder()
    {
        AddProject("foo", "bar");
        AddProject("bar", "bar-draft", draft: true);

        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/media/bar/cover.png")).StatusCode);
    }

    [Fact]
    public async Task Does_not_serve_a_published_project_whose_slug_differs_from_its_folder()
    {
        AddProject("foo", "bar");

        var client = Client();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/foo/cover.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/bar/cover.png")).StatusCode);
    }

    [Fact]
    public async Task Site_starts_and_media_is_404_when_projects_folder_does_not_exist()
    {
        var client = Client();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/cover.png")).StatusCode);
    }

    [Fact]
    public async Task Site_starts_when_the_content_folder_does_not_exist()
    {
        var client = CreateFactory(Path.Combine(_root, "does-not-exist")).CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/cover.png")).StatusCode);
    }
}
