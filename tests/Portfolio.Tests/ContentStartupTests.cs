using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

public sealed class ContentStartupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-startup-" + Guid.NewGuid().ToString("N"));

    public ContentStartupTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string rel, string text)
    {
        var path = Path.Combine(_root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private void Basics()
    {
        Write("site.yml", "name: N\ntagline: T\nintro: I\n");
        Write("cv.yml", "experience: []\n");
    }

    private void Project(string folder, string slug, string team = "solo", string type = "solo", string extra = "", bool cover = true)
    {
        Write($"projects/{folder}/index.md",
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: {team}\nengine: Godot\ncontext: c\ntype: {type}\ncover: cover.webp\ncoverAlt: a\n{extra}\n---\nBody\n");
        if (cover)
        {
            Write($"projects/{folder}/cover.webp", "x");
        }
    }

    [Fact]
    public void Valid_content_loads()
    {
        Basics();
        Project("alpha", "alpha");

        var store = ContentStartup.LoadOrThrow(_root);

        Assert.Equal("alpha", Assert.Single(store.Projects).Slug);
    }

    [Fact]
    public void Missing_projects_folder_fails_even_when_site_and_cv_exist()
    {
        Basics();

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        var error = Assert.Single(ex.Errors);
        Assert.Equal(Path.Combine(_root, "projects"), error.File);
        Assert.Contains("not found", error.Message);
    }

    [Fact]
    public void Missing_content_root_fails_naming_projects_site_and_cv()
    {
        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(Path.Combine(_root, "nope")));

        Assert.Equal(3, ex.Errors.Count);
        Assert.Contains("projects", ex.Message);
        Assert.Contains("site.yml", ex.Message);
        Assert.Contains("cv.yml", ex.Message);
    }

    [Fact]
    public void Empty_projects_folder_is_valid_when_site_and_cv_exist()
    {
        Basics();
        Directory.CreateDirectory(Path.Combine(_root, "projects"));

        Assert.Empty(ContentStartup.LoadOrThrow(_root).Projects);
    }

    [Fact]
    public void Empty_projects_folder_still_requires_site_and_cv()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Contains("site.yml", ex.Message);
        Assert.Contains("cv.yml", ex.Message);
    }

    [Fact]
    public void One_exception_lists_every_error_naming_file_and_field()
    {
        Basics();
        Project("alpha", "wrong", team: "3");
        Project("beta", "beta", extra: "links:\n  - {label: x, url: \"http://x.test\", kind: itch}");
        Project("gamma", "gamma", cover: false);

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Equal(4, ex.Errors.Count);
        var alpha = Path.Combine(_root, "projects", "alpha", "index.md");
        var beta = Path.Combine(_root, "projects", "beta", "index.md");
        var gamma = Path.Combine(_root, "projects", "gamma", "index.md");
        Assert.Contains($"{alpha}: field 'slug'", ex.Message);
        Assert.Contains($"{alpha}: field 'team'", ex.Message);
        Assert.Contains($"{beta}: field 'links[0].url'", ex.Message);
        Assert.Contains($"{gamma}: field 'cover'", ex.Message);
        Assert.Contains("4 error", ex.Message);
    }

    [Fact]
    public void Duplicate_slug_across_folders_fails()
    {
        Basics();
        Project("alpha", "alpha");
        Project("beta", "alpha");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Contains(ex.Errors, e => e.Field == "slug" && e.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
    }
}
