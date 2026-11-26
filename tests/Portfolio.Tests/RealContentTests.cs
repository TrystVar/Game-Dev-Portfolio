using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>The real content/ folder in the repository loads cleanly, is served, and refuses startup when its required parts are removed.</summary>
public sealed class RealContentTests : IDisposable
{
    private static readonly string ContentDir = Path.Combine(RepoPaths.Root, "content");

    private static readonly string ProjectsDir = Path.Combine(ContentDir, "projects");

    /// <summary>Folders under content/projects whose index.md says <c>draft: true</c>, plus the <c>_template</c> folder.</summary>
    private static IEnumerable<string> HiddenFolders() =>
        Directory.GetDirectories(ProjectsDir).Select(d => Path.GetFileName(d)).Where(f =>
            f.StartsWith('_')
            || (File.Exists(Path.Combine(ProjectsDir, f, "index.md"))
                && File.ReadLines(Path.Combine(ProjectsDir, f, "index.md"))
                    .Any(l => l.Trim().Equals("draft: true", StringComparison.OrdinalIgnoreCase))));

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

    private string CopyContent()
    {
        var copy = Path.Combine(Path.GetTempPath(), "portfolio-real-" + Guid.NewGuid().ToString("N"));
        _temps.Add(copy);
        CopyDir(ContentDir, copy);
        return copy;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.GetDirectories(from))
        {
            CopyDir(dir, Path.Combine(to, Path.GetFileName(dir)));
        }
    }

    private HttpClient Client(string root)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", root));
        _factories.Add(factory);
        return factory.CreateClient();
    }

    // --- the real content loads ---

    [Fact]
    public void Real_content_loads_with_no_errors()
    {
        Assert.Empty(ContentLoader.Load(ContentDir).Errors);
        _ = ContentStartup.LoadOrThrow(ContentDir);
    }

    [Fact]
    public void Real_content_has_visible_projects_with_essomenic_featured_first()
    {
        var projects = ContentLoader.Load(ContentDir).Store.Projects;

        Assert.NotEmpty(projects);
        Assert.Equal("essomenic", projects[0].Slug);
        Assert.True(projects[0].Featured);
    }

    [Fact]
    public void Drafts_and_the_template_are_not_loaded()
    {
        var store = ContentLoader.Load(ContentDir).Store;

        Assert.Contains("_template", HiddenFolders());
        foreach (var folder in HiddenFolders())
        {
            Assert.DoesNotContain(store.Projects, p => p.Folder == folder || p.Slug == folder);
        }

        Assert.Null(store.GetProject("your-project-slug"));
        Assert.DoesNotContain(store.Projects, p => p.Draft);
        Assert.DoesNotContain(store.Projects, p => p.Folder.StartsWith('_'));
    }

    [Fact]
    public void Real_cv_has_the_expected_sections_and_no_contact_details()
    {
        var cv = ContentLoader.Load(ContentDir).Store.Cv;

        Assert.NotEmpty(cv.Experience);
        Assert.NotEmpty(cv.Education);
        Assert.NotEmpty(cv.Skills);
        Assert.NotEmpty(cv.Languages);

        var text = string.Join('\n', new[] { cv.Experience, cv.Education }.SelectMany(e => e).SelectMany(e =>
            new[] { e.Title, e.Organisation, e.Place, e.Start, e.End, e.Note ?? string.Empty }.Concat(e.Points).Concat(e.Tags))
            .Concat(cv.Skills.SelectMany(s => s.Items.Prepend(s.Group)))
            .Concat(cv.Languages.SelectMany(l => new[] { l.Name, l.Level })));

        Assert.DoesNotContain('@', text);
        Assert.DoesNotContain("email", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("phone", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"\+?\d[\d\s().-]{7,}\d", text);
    }

    [Fact]
    public void Real_site_settings_parse_and_contain_no_email()
    {
        var site = ContentLoader.Load(ContentDir).Store.Site;

        Assert.False(string.IsNullOrWhiteSpace(site.Name));
        Assert.NotEmpty(site.Nav);
        Assert.NotEmpty(site.Social);
        Assert.False(string.IsNullOrWhiteSpace(site.Summary));
        Assert.DoesNotContain('@', site.Summary);
        var text = string.Join('\n', new[] { site.Name, site.Tagline, site.Intro, site.Summary }
            .Concat(site.Nav.SelectMany(n => new[] { n.Label, n.Path }))
            .Concat(site.Social.SelectMany(s => new[] { s.Label, s.Url })));
        Assert.DoesNotContain('@', text);
        Assert.DoesNotContain("mailto:", text, StringComparison.OrdinalIgnoreCase);
    }

    // --- startup refuses when required content is missing ---

    [Theory]
    [InlineData("site.yml")]
    [InlineData("cv.yml")]
    public void Startup_fails_naming_the_file_when_a_required_file_is_missing(string file)
    {
        var root = CopyContent();
        File.Delete(Path.Combine(root, file));

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(root));

        var error = Assert.Single(ex.Errors);
        Assert.Equal(Path.Combine(root, file), error.File);
        Assert.Contains(file, ex.Message);
    }

    [Fact]
    public void Startup_fails_naming_the_projects_folder_when_it_is_missing()
    {
        var root = CopyContent();
        Directory.Delete(Path.Combine(root, "projects"), recursive: true);

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(root));

        var error = Assert.Single(ex.Errors);
        Assert.Equal(Path.Combine(root, "projects"), error.File);
        Assert.Contains("projects", ex.Message);
    }

    [Theory]
    [InlineData("site.yml")]
    [InlineData("cv.yml")]
    [InlineData("projects")]
    public void The_host_does_not_start_when_a_required_part_is_missing(string part)
    {
        var root = CopyContent();
        var path = Path.Combine(root, part);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            File.Delete(path);
        }

        var ex = Assert.ThrowsAny<Exception>(() => Client(root));

        Assert.Contains(part, ex.ToString(), StringComparison.Ordinal);
    }

    // --- covers exist and are served ---

    [Fact]
    public void Every_visible_project_cover_file_exists_in_its_folder()
    {
        foreach (var p in ContentLoader.Load(ContentDir).Store.Projects.Where(p => p.Size == ProjectSize.Full))
        {
            Assert.True(File.Exists(Path.Combine(ContentDir, "projects", p.Folder, p.Cover!)), $"{p.Slug}: cover {p.Cover} missing");
        }
    }

    [Fact]
    public async Task Every_visible_project_cover_is_served_with_the_files_bytes_and_drafts_and_template_are_404()
    {
        var client = Client(ContentDir);

        foreach (var p in ContentLoader.Load(ContentDir).Store.Projects.Where(p => p.Size == ProjectSize.Full))
        {
            var response = await client.GetAsync($"/media/{p.Slug}/{p.Cover}");
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"/media/{p.Slug}/{p.Cover} returned {response.StatusCode}");
            Assert.Equal(
                await File.ReadAllBytesAsync(Path.Combine(ContentDir, "projects", p.Folder, p.Cover!)),
                await response.Content.ReadAsByteArrayAsync());
        }

        var urls = HiddenFolders().Append("your-project-slug").Select(f => $"/media/{f}/cover.webp");
        foreach (var url in urls)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        }
    }
}
