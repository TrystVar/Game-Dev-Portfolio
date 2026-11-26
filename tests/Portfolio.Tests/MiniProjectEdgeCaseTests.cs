using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Failure paths and edge cases for mini-projects (issue #65), written against its acceptance criteria.</summary>
public sealed class MiniProjectEdgeCaseTests : IDisposable
{
    private static readonly string ContentDir = Path.Combine(RepoPaths.Root, "content");

    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-mini-" + Guid.NewGuid().ToString("N"));
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public MiniProjectEdgeCaseTests()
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

    private void Add(string slug, string header, string title = "", params string[] files)
    {
        var dir = Path.Combine(_root, "projects", slug);
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {(title == "" ? slug : title)}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\n{header}\n---\nBody\n");
        foreach (var file in files)
        {
            File.WriteAllText(Path.Combine(dir, file), "x");
        }
    }

    private ContentLoadResult Load() => ContentLoader.Load(_root);

    private IContentStore LoadClean()
    {
        var result = Load();
        Assert.Empty(result.Errors);
        return result.Store;
    }

    // --- size values ---

    [Theory]
    [InlineData("size: MINI")]
    [InlineData("size: mInI")]
    [InlineData("size:    mini   ")]
    public void Size_mini_accepts_any_casing_and_surrounding_whitespace(string line)
    {
        Add("m", line);

        Assert.Equal(ProjectSize.Mini, LoadClean().GetProject("m")!.Size);
    }

    [Theory]
    [InlineData("size: FULL", ProjectSize.Full)]
    public void Size_full_accepts_any_casing_and_needs_a_cover(string line, ProjectSize expected)
    {
        Add("f", line + "\ncover: cover.webp\ncoverAlt: a", files: "cover.webp");

        Assert.Equal(expected, LoadClean().GetProject("f")!.Size);
    }

    [Theory]
    [InlineData("size: huge")]
    [InlineData("size: 0")]
    [InlineData("size: 1")]
    [InlineData("size: true")]
    [InlineData("size: \"\"")]
    [InlineData("size: \"   \"")]
    [InlineData("size:")]
    [InlineData("size: mini mini")]
    [InlineData("size: [mini]")]
    public void Bad_size_fails_naming_the_file_and_the_field_even_when_a_cover_is_present(string line)
    {
        Add("m", line + "\ncover: cover.webp\ncoverAlt: a", files: "cover.webp");

        var errors = Load().Errors;

        var error = Assert.Single(errors, e => e.Field == "size");
        Assert.EndsWith(Path.Combine("m", "index.md"), error.File);
    }

    [Fact]
    public void Unknown_size_message_lists_the_allowed_values()
    {
        Add("m", "size: huge");

        var error = Assert.Single(Load().Errors, e => e.Field == "size");

        Assert.Contains("full", error.Message, StringComparison.Ordinal);
        Assert.Contains("mini", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Size_is_case_sensitive_as_a_field_name()
    {
        // "Size" is an unknown extra field, so the project stays Full and therefore needs a cover.
        Add("m", "Size: mini");

        Assert.Contains(Load().Errors, e => e.Field == "cover");
    }

    // --- mini without cover or media ---

    [Fact]
    public void Mini_with_empty_media_list_and_no_cover_is_valid()
    {
        Add("m", "size: mini\nmedia: []");

        var project = LoadClean().GetProject("m")!;

        Assert.Empty(project.Media);
        Assert.Null(project.Cover);
    }

    [Theory]
    [InlineData("cover: \"\"\ncoverAlt: \"\"")]
    [InlineData("cover:\ncoverAlt:")]
    [InlineData("cover: \"  \"")]
    [InlineData("coverAlt: only alt text")]
    public void Mini_with_blank_or_partial_cover_fields_is_valid(string cover)
    {
        Add("m", "size: mini\n" + cover);

        Assert.Equal(ProjectSize.Mini, LoadClean().GetProject("m")!.Size);
    }

    [Fact]
    public void Mini_keeps_its_links_roles_and_tags_without_a_cover()
    {
        Add("m", "size: mini\ntags: [Modding]\nlinks:\n  - {label: Page, url: https://example.com/x, kind: itch}");

        var project = LoadClean().GetProject("m")!;

        Assert.Single(project.Links);
        Assert.Equal(["Modding"], project.Tags);
        Assert.Equal(["programmer"], project.Roles);
    }

    [Theory]
    [InlineData("")]
    [InlineData("cover:\ncoverAlt: a")]
    [InlineData("cover: \"\"\ncoverAlt: a")]
    [InlineData("cover: cover.webp")]
    [InlineData("cover: \"  \"\ncoverAlt: a")]
    public void Full_without_a_usable_cover_or_alt_fails_naming_the_field(string header)
    {
        Add("f", header, files: "cover.webp");

        var errors = Load().Errors;

        Assert.Contains(errors, e => e.Field is "cover" or "coverAlt");
        Assert.All(errors, e => Assert.EndsWith(Path.Combine("f", "index.md"), e.File));
    }

    [Fact]
    public void Absent_size_with_no_cover_behaves_as_full_and_fails()
    {
        Add("f", "");

        var errors = Load().Errors;

        Assert.Contains(errors, e => e.Field == "cover");
        Assert.Contains(errors, e => e.Field == "coverAlt");
    }

    // --- mini files are still validated ---

    [Theory]
    [InlineData("cover: cover.exe", "cover.exe")]
    [InlineData("cover: cover.svg", "cover.svg")]
    [InlineData("cover: cover", "cover")]
    [InlineData("cover: ../outside.png", "../outside.png")]
    [InlineData("cover: sub/../../outside.png", "outside.png")]
    [InlineData("cover: /etc/passwd", "passwd")]
    [InlineData("cover: nope.png", "other.png")]
    public void Mini_with_a_bad_cover_fails_on_cover(string header, string existingFile)
    {
        File.WriteAllText(Path.Combine(_root, "projects", "outside.png"), "x");
        Add("m", "size: mini\ncoverAlt: a\n" + header, files: existingFile.Contains('/') ? [] : [existingFile]);

        var errors = Load().Errors;

        var error = Assert.Single(errors, e => e.Field.StartsWith("cover", StringComparison.Ordinal) && e.Field != "coverAlt");
        Assert.EndsWith(Path.Combine("m", "index.md"), error.File);
    }

    [Theory]
    [InlineData("gone.png")]
    [InlineData("../outside.png")]
    [InlineData("clip.exe")]
    [InlineData("notes.txt")]
    public void Mini_with_a_bad_media_file_fails(string src)
    {
        File.WriteAllText(Path.Combine(_root, "projects", "outside.png"), "x");
        Add("m", $"size: mini\nmedia:\n  - {{kind: image, src: \"{src}\", alt: x}}", files: ["clip.exe", "notes.txt"]);

        var errors = Load().Errors;

        Assert.Contains(errors, e => e.Field.StartsWith("media", StringComparison.Ordinal));
        Assert.All(errors, e => Assert.EndsWith(Path.Combine("m", "index.md"), e.File));
    }

    [Fact]
    public void Mini_with_an_existing_valid_cover_and_media_loads()
    {
        Add("m", "size: mini\ncover: cover.webp\ncoverAlt: a\nmedia:\n  - {kind: image, src: shot.png, alt: x}", files: ["cover.webp", "shot.png"]);

        var project = LoadClean().GetProject("m")!;

        Assert.Equal("cover.webp", project.Cover);
        Assert.Single(project.Media);
    }

    // --- drafts ---

    [Fact]
    public void Draft_mini_is_never_loaded_even_without_cover_or_with_a_missing_cover_file()
    {
        Add("d1", "size: mini\ndraft: true");
        Add("d2", "size: mini\ndraft: true\ncover: missing.png\ncoverAlt: a");
        Add("keep", "size: mini");

        var result = Load();

        Assert.Empty(result.Errors);
        Assert.Equal(["keep"], result.Store.Projects.Select(p => p.Slug));
        Assert.Null(result.Store.GetProject("d1"));
    }

    [Fact]
    public void Draft_full_without_a_cover_is_still_skipped_as_before()
    {
        Add("d", "draft: true");

        var result = Load();

        Assert.Empty(result.Store.Projects);
        Assert.DoesNotContain(result.Errors, e => e.Field is "cover" or "coverAlt");
    }

    // --- ordering ---

    [Fact]
    public void Ordering_with_mixed_sizes_ignores_size_featured_then_order_then_title()
    {
        Add("full-b", "order: 2\ncover: cover.webp\ncoverAlt: a", "Bravo", "cover.webp");
        Add("mini-a", "size: mini\norder: 2", "alpha");
        Add("mini-f", "size: mini\nfeatured: true\norder: 50", "Foxtrot");
        Add("full-f", "featured: true\norder: 5\ncover: cover.webp\ncoverAlt: a", "Echo", "cover.webp");
        Add("mini-none", "size: mini", "Aardvark");
        Add("full-none", "cover: cover.webp\ncoverAlt: a", "Zulu", "cover.webp");
        Add("mini-1", "size: MINI\norder: 1", "Yankee");

        var slugs = LoadClean().Projects.Select(p => p.Slug);

        Assert.Equal(["full-f", "mini-f", "mini-1", "mini-a", "full-b", "mini-none", "full-none"], slugs);
    }

    // --- real content and startup ---

    [Fact]
    public void Real_content_has_the_two_converted_minis_without_cover_files()
    {
        var result = ContentLoader.Load(ContentDir);

        Assert.Empty(result.Errors);
        foreach (var slug in new[] { "baboons-of-babel", "card-person" })
        {
            var project = result.Store.GetProject(slug);
            Assert.NotNull(project);
            Assert.Equal(ProjectSize.Mini, project!.Size);
            Assert.Null(project.Cover);
            Assert.Null(project.CoverAlt);
            Assert.Empty(project.Media);
            Assert.False(File.Exists(Path.Combine(ContentDir, "projects", slug, "cover.png")));
        }

        Assert.All(
            result.Store.Projects.Where(p => p.Size == ProjectSize.Full),
            p => Assert.False(string.IsNullOrWhiteSpace(p.Cover) || string.IsNullOrWhiteSpace(p.CoverAlt)));
    }

    [Fact]
    public async Task Site_starts_on_real_content_and_lists_the_minis_on_the_home_page()
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", ContentDir));
        _factories.Add(factory);

        var response = await factory.CreateClient().GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();
        var main = TestSite.Between(html, "<main", "</main>");
        var headings = Regex.Matches(main, @"<h2[^>]*>(.*?)</h2>", RegexOptions.Singleline)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Trim())).ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var store = ContentLoader.Load(ContentDir).Store;
        Assert.Contains(store.GetProject("baboons-of-babel")!.Title, headings);
        Assert.Contains(store.GetProject("card-person")!.Title, headings);
    }

    [Fact]
    public async Task Site_starts_and_lists_a_mini_with_no_cover_and_no_media()
    {
        Add("m", "size: mini", "Tiny mini");
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
        _factories.Add(factory);

        var response = await factory.CreateClient().GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Tiny mini", html);
    }

    [Fact]
    public void Startup_refuses_a_bad_size_naming_the_field()
    {
        Add("m", "size: huge");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Contains(ex.Errors, e => e.Field == "size");
    }
}
