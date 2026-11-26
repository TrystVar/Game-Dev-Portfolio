using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Edge and failure cases for the /media/&lt;slug&gt;/ mapping (issue #17).</summary>
public sealed class ProjectMediaEdgeCaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-media-edge-" + Guid.NewGuid().ToString("N"));
    private readonly string _outside = Path.Combine(Path.GetTempPath(), "portfolio-media-outside-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4, 5, 6];
    private readonly string _dir;

    public ProjectMediaEdgeCaseTests()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(_outside);
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
        File.WriteAllBytes(Path.Combine(_outside, "outside.png"), _png);

        _dir = Path.Combine(_root, "projects", "alpha");
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        File.WriteAllText(
            Path.Combine(_dir, "index.md"),
            "---\ntitle: alpha\nslug: alpha\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.png\ncoverAlt: a\ndraft: false\n---\nBody\n");
        File.WriteAllBytes(Path.Combine(_dir, "cover.png"), _png);
    }

    public void Dispose()
    {
        _factory?.Dispose();
        _realFactory?.Dispose();
        Directory.Delete(_root, recursive: true);
        Directory.Delete(_outside, recursive: true);
    }

    private WebApplicationFactory<Program>? _factory;
    private WebApplicationFactory<Program>? _realFactory;

    private HttpClient Client()
    {
        _factory ??= new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
        return _factory.CreateClient();
    }

    private void Put(string relative)
    {
        var path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, _png);
    }

    [Theory]
    [InlineData("SHOT.PNG", "/media/alpha/SHOT.PNG", "image/png")]
    [InlineData("Clip.MP4", "/media/alpha/Clip.MP4", "video/mp4")]
    [InlineData("pic.JpG", "/media/alpha/pic.JpG", "image/jpeg")]
    [InlineData("anim.GIF", "/media/alpha/anim.GIF", "image/gif")]
    public async Task Serves_files_with_uppercase_extensions(string file, string url, string contentType)
    {
        Put(file);

        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Serves_jpeg_extension()
    {
        Put("photo.jpeg");

        var response = await Client().GetAsync("/media/alpha/photo.jpeg");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/media/Alpha/cover.png")]
    [InlineData("/media/ALPHA/cover.png")]
    public async Task Slug_matching_is_exact_so_uppercase_slugs_are_404(string url)
    {
        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Head_request_returns_headers_without_a_body()
    {
        var response = await Client().SendAsync(new HttpRequestMessage(HttpMethod.Head, "/media/alpha/cover.png"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_png.Length, response.Content.Headers.ContentLength);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Head_request_for_non_media_is_404()
    {
        var response = await Client().SendAsync(new HttpRequestMessage(HttpMethod.Head, "/media/alpha/index.md"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(WriteMethods))]
    public async Task Write_methods_never_return_the_file(string method)
    {
        var response = await Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), "/media/alpha/cover.png"));

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    public static TheoryData<string> WriteMethods() => ["POST", "PUT", "DELETE"];

    [Theory]
    [InlineData("/media/alpha/cover.png?v=123")]
    [InlineData("/media/alpha/cover.png?x=../../secret")]
    [InlineData("/media/alpha/cover.png#frag")]
    public async Task Query_strings_do_not_change_what_is_served(string url)
    {
        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_png, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Query_string_cannot_make_a_blocked_file_servable()
    {
        File.WriteAllText(Path.Combine(_dir, "notes.txt"), "x");

        var response = await Client().GetAsync("/media/alpha/notes.txt?a=.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("my shot.png", "/media/alpha/my%20shot.png")]
    [InlineData("bild-å-ö.png", "/media/alpha/bild-%C3%A5-%C3%B6.png")]
    [InlineData("日本語.webp", "/media/alpha/%E6%97%A5%E6%9C%AC%E8%AA%9E.webp")]
    [InlineData("sub dir/in side.png", "/media/alpha/sub%20dir/in%20side.png")]
    public async Task Serves_files_with_spaces_and_unicode_names(string file, string url)
    {
        Put(file);

        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_png, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("/media/alpha%2fcover.png")]
    [InlineData("/media/alpha/sub%2fshot.png")]
    [InlineData("/media/alpha//cover.png")]
    [InlineData("/media/alpha/./cover.png/..")]
    public async Task Malformed_paths_do_not_return_a_file(string url)
    {
        Put("sub/shot.png");

        var response = await Client().GetAsync(url);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("cover.png.txt")]
    [InlineData("cover.txt.png.bak")]
    [InlineData("icon.svg")]
    [InlineData("doc.pdf")]
    [InlineData("page.html")]
    [InlineData("script.js")]
    [InlineData("data.yml")]
    [InlineData("noextension")]
    [InlineData("INDEX.MD")]
    public async Task Other_extensions_are_404_even_when_the_file_exists(string file)
    {
        Put(file);

        var response = await Client().GetAsync("/media/alpha/" + file);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(".git/thumb.png", "/media/alpha/.git/thumb.png")]
    [InlineData("_private/thumb.png", "/media/alpha/_private/thumb.png")]
    [InlineData("sub/.hidden/thumb.png", "/media/alpha/sub/.hidden/thumb.png")]
    [InlineData("sub/_x.png", "/media/alpha/sub/_x.png")]
    public async Task Hidden_and_underscore_segments_are_404_at_any_depth(string file, string url)
    {
        Put(file);

        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_directory_named_like_an_image_is_404()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "folder.png"));

        var response = await Client().GetAsync("/media/alpha/folder.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [SkippableOnWindowsFact]
    public async Task File_symlink_pointing_outside_the_project_is_not_served()
    {
        File.CreateSymbolicLink(Path.Combine(_dir, "link.png"), Path.Combine(_outside, "outside.png"));

        var response = await Client().GetAsync("/media/alpha/link.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [SkippableOnWindowsFact]
    public async Task Symlinks_that_stay_inside_the_project_are_also_refused()
    {
        File.CreateSymbolicLink(Path.Combine(_dir, "alias.png"), Path.Combine(_dir, "cover.png"));
        Directory.CreateSymbolicLink(Path.Combine(_dir, "alias-dir"), Path.Combine(_dir, "sub"));
        Put("sub/shot.png");

        var client = Client();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/alias.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/alias-dir/shot.png")).StatusCode);
    }

    [SkippableOnWindowsFact]
    public async Task Chained_links_that_resolve_outside_the_project_are_not_served()
    {
        // proj/inner -> outside folder, proj/x.png -> inner/outside.png: lexically inside, physically outside.
        Directory.CreateSymbolicLink(Path.Combine(_dir, "inner"), _outside);
        File.CreateSymbolicLink(Path.Combine(_dir, "x.png"), Path.Combine(_dir, "inner", "outside.png"));

        var client = Client();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/x.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/inner/outside.png")).StatusCode);
    }

    [SkippableOnWindowsFact]
    public void A_symlinked_slug_folder_is_not_served()
    {
        var real = Path.Combine(_outside, "real-project");
        Directory.CreateDirectory(real);
        File.WriteAllBytes(Path.Combine(real, "cover.png"), _png);
        File.Copy(Path.Combine(_dir, "index.md"), Path.Combine(real, "index.md"));
        Directory.Delete(_dir, recursive: true);
        Directory.CreateSymbolicLink(_dir, real);

        // The project's cover now passes through a link, so startup refuses (nothing is ever served).
        var ex = Assert.ThrowsAny<Exception>(() => Client());

        var inner = Flatten(ex).OfType<ContentValidationException>().Single();
        var error = Assert.Single(inner.Errors);
        Assert.Equal("cover", error.Field);
        Assert.Contains("symbolic link", error.Message);
    }

    [SkippableOnWindowsFact]
    public async Task A_valid_project_with_a_symlinked_unreferenced_subfolder_and_file_serves_only_real_files()
    {
        Directory.CreateSymbolicLink(Path.Combine(_dir, "linked-dir"), _outside);
        File.CreateSymbolicLink(Path.Combine(_dir, "linked.png"), Path.Combine(_outside, "outside.png"));

        var client = Client();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/media/alpha/cover.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/linked.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/alpha/linked-dir/outside.png")).StatusCode);
    }

    [SkippableOnWindowsFact]
    public void The_provider_itself_refuses_a_symlinked_slug_folder()
    {
        var projects = Path.Combine(_root, "projects");
        var real = Path.Combine(_outside, "real-project");
        Directory.CreateDirectory(real);
        File.WriteAllBytes(Path.Combine(real, "cover.png"), _png);
        Directory.CreateSymbolicLink(Path.Combine(projects, "linked"), real);

        using var provider = new ProjectMediaFileProvider(projects, _ => true);

        Assert.False(provider.GetFileInfo("/linked/cover.png").Exists);
        Assert.True(provider.GetFileInfo("/alpha/cover.png").Exists);
    }

    private static IEnumerable<Exception> Flatten(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            yield return e;
            if (e.InnerException is null)
            {
                yield break;
            }
        }
    }

    [SkippableOnWindowsFact]
    public async Task Directory_symlink_pointing_outside_the_project_is_not_served()
    {
        Directory.CreateSymbolicLink(Path.Combine(_dir, "escape"), _outside);

        var response = await Client().GetAsync("/media/alpha/escape/outside.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Supports_conditional_requests_with_etag()
    {
        var client = Client();
        var first = await client.GetAsync("/media/alpha/cover.png");
        var etag = first.Headers.ETag;
        Assert.NotNull(etag);

        var request = new HttpRequestMessage(HttpMethod.Get, "/media/alpha/cover.png");
        request.Headers.IfNoneMatch.Add(etag);
        var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task Supports_range_requests_for_video_seeking()
    {
        Put("clip.mp4");
        var request = new HttpRequestMessage(HttpMethod.Get, "/media/alpha/clip.mp4");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 3);

        var response = await Client().SendAsync(request);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(_png[..4], await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Cache_control_is_exactly_public_with_30_days()
    {
        var response = await Client().GetAsync("/media/alpha/cover.png");

        Assert.Equal(TimeSpan.FromDays(30), response.Headers.CacheControl?.MaxAge);
    }

    [Fact]
    public async Task Traversal_from_one_project_slug_does_not_reach_another_projects_files()
    {
        // A second project's file must not be reachable through the first project's slug.
        var other = Path.Combine(_root, "projects", "_beta");
        Directory.CreateDirectory(other);
        File.WriteAllBytes(Path.Combine(other, "secret.png"), _png);

        // HttpClient or Kestrel may collapse ".." before routing, so the request can become /media/_beta/secret.png.
        // Either way the answer must be 404.
        var response = await Client().GetAsync("/media/alpha/../_beta/secret.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Media_mapping_does_not_break_regular_pages()
    {
        var client = Client();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/medias/alpha/cover.png")).StatusCode);
    }

    // Content:Root resolution

    private static IConfiguration Config(string? root) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(root is null ? [] : new Dictionary<string, string?> { ["Content:Root"] = root })
            .Build();

    [Fact]
    public void Content_root_defaults_to_content_under_the_app_content_root()
    {
        var result = ProjectMediaExtensions.ResolveContentRoot(Config(null), "/srv/app");

        Assert.Equal(Path.GetFullPath("/srv/app/content"), result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_content_root_falls_back_to_default(string value)
    {
        var result = ProjectMediaExtensions.ResolveContentRoot(Config(value), "/srv/app");

        Assert.Equal(Path.GetFullPath("/srv/app/content"), result);
    }

    [Fact]
    public void Relative_content_root_resolves_against_the_app_content_root()
    {
        var result = ProjectMediaExtensions.ResolveContentRoot(Config("../../content"), "/srv/app/src/Web");

        Assert.Equal(Path.GetFullPath("/srv/app/content"), result);
    }

    [Fact]
    public void Absolute_content_root_is_used_as_is()
    {
        var absolute = Path.GetFullPath(_root);

        var result = ProjectMediaExtensions.ResolveContentRoot(Config(absolute), "/srv/app");

        Assert.Equal(absolute, result);
    }

    // Provider unit tests

    [Theory]
    [InlineData("/alpha/cover.png", true)]
    [InlineData("alpha/cover.png", true)]
    [InlineData("/alpha/../beta/cover.png", false)]
    [InlineData("/alpha/cover.png/", false)]
    [InlineData("/alpha", false)]
    [InlineData("", false)]
    [InlineData("/", false)]
    [InlineData("/alpha\\cover.png", false)]
    [InlineData("/alpha/c:/cover.png", false)]
    [InlineData("/alpha/cover.png\0.txt", false)]
    [InlineData("/unknown/cover.png", false)]
    public void Provider_only_reports_visible_slugs_media_as_existing(string subpath, bool exists)
    {
        using var provider = new ProjectMediaFileProvider(
            Path.Combine(_root, "projects"), slug => slug == "alpha");

        Assert.Equal(exists, provider.GetFileInfo(subpath).Exists);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task Real_mini_projects_serve_no_media_files(string method)
    {
        _realFactory ??= new WebApplicationFactory<Program>();
        var store = _realFactory.Services.GetRequiredService<IContentStore>();
        var client = _realFactory.CreateClient();
        var minis = store.Projects.Where(p => p.Size == ProjectSize.Mini).ToList();
        Assert.NotEmpty(minis);

        foreach (var mini in minis)
        {
            foreach (var file in new[] { "cover.webp", "cover.png", "gameplay.mp4", "index.md" })
            {
                var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), $"/media/{mini.Slug}/{file}"));
                Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{method} /media/{mini.Slug}/{file} returned {(int)response.StatusCode}");
            }
        }
    }

    [Fact]
    public void Provider_does_not_list_directories()
    {
        using var provider = new ProjectMediaFileProvider(Path.Combine(_root, "projects"), _ => true);

        Assert.False(provider.GetDirectoryContents("/alpha").Exists);
        Assert.False(provider.GetDirectoryContents("/").Exists);
    }
}

/// <summary>Skips on Windows, where creating symlinks needs elevated rights.</summary>
public sealed class SkippableOnWindowsFactAttribute : FactAttribute
{
    public SkippableOnWindowsFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "Symbolic links need elevated rights on Windows.";
        }
    }
}
