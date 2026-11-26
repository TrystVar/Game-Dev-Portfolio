using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

public sealed class ContentLoaderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-content-" + Guid.NewGuid().ToString("N"));

    public ContentLoaderTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void AddProject(string folder, string slug, string extra = "", string title = "")
    {
        var dir = Path.Combine(_root, "projects", folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {(title == "" ? slug : title)}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\n{extra}\n---\nBody of {slug}\n");
        File.WriteAllText(Path.Combine(dir, "cover.webp"), "bytes");
    }

    private IContentStore LoadClean()
    {
        var result = ContentLoader.Load(_root);
        Assert.Empty(result.Errors);
        return result.Store;
    }

    [Fact]
    public void Loads_projects_cv_and_site()
    {
        AddProject("alpha", "alpha");

        var store = LoadClean();

        Assert.Equal("Body of alpha", store.GetProject("alpha")!.Body);
        Assert.Equal("N", store.Site.Name);
        Assert.Empty(store.Cv.Experience);
        Assert.Null(store.GetProject("missing"));
    }

    [Fact]
    public void Missing_projects_folder_is_an_error_and_an_empty_one_gives_no_projects()
    {
        var missing = ContentLoader.Load(_root);
        Assert.Empty(missing.Store.Projects);
        var error = Assert.Single(missing.Errors);
        Assert.Equal(Path.Combine(_root, "projects"), error.File);

        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        Assert.Empty(LoadClean().Projects);
    }

    [Fact]
    public void Skips_drafts_and_underscore_folders()
    {
        AddProject("alpha", "alpha");
        AddProject("hidden", "hidden", "draft: true");
        AddProject("_template", "template");

        var store = LoadClean();

        Assert.Equal(["alpha"], store.Projects.Select(p => p.Slug));
        Assert.Null(store.GetProject("hidden"));
    }

    [Fact]
    public void A_draft_with_missing_fields_does_not_produce_errors()
    {
        var dir = Path.Combine(_root, "projects", "thesis");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "index.md"), "---\ntitle: TBD\ndraft: true\n---\n");

        Assert.Empty(LoadClean().Projects);
    }

    [Fact]
    public void Orders_featured_first_then_order_then_title_with_unordered_last()
    {
        AddProject("a", "a", "order: 2", "Alpha");
        AddProject("b", "b", "order: 1", "Beta");
        AddProject("c", "c", "featured: true\norder: 9", "Gamma");
        AddProject("d", "d", "", "Delta");
        AddProject("e", "e", "order: 1", "alpha-two");
        AddProject("f", "f", "featured: true\norder: 9", "Aardvark");

        var slugs = LoadClean().Projects.Select(p => p.Slug);

        Assert.Equal(["f", "c", "e", "b", "a", "d"], slugs);
    }

    [Fact]
    public void Mini_and_full_projects_share_one_ordering_and_mini_needs_no_cover()
    {
        AddProject("a", "a", "order: 2", "Alpha");
        var mini = Path.Combine(_root, "projects", "m");
        Directory.CreateDirectory(mini);
        File.WriteAllText(
            Path.Combine(mini, "index.md"),
            "---\ntitle: Mini\nslug: m\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\nsize: mini\norder: 1\n---\nBody\n");
        AddProject("z", "z", "featured: true", "Zed");

        var store = LoadClean();

        Assert.Equal(["z", "m", "a"], store.Projects.Select(p => p.Slug));
        Assert.Equal(Portfolio.Web.Content.Models.ProjectSize.Mini, store.GetProject("m")!.Size);
    }

    [Fact]
    public void Adding_and_removing_a_folder_changes_the_result_without_code_changes()
    {
        AddProject("alpha", "alpha");
        Assert.Single(LoadClean().Projects);

        AddProject("beta", "beta");
        Assert.Equal(2, LoadClean().Projects.Count);

        Directory.Delete(Path.Combine(_root, "projects", "alpha"), recursive: true);
        Assert.Equal(["beta"], LoadClean().Projects.Select(p => p.Slug));
    }

    [Fact]
    public void Folder_without_index_is_reported()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects", "empty"));

        var result = ContentLoader.Load(_root);

        var error = Assert.Single(result.Errors);
        Assert.Contains("empty", error.File);
    }

    [Fact]
    public void Missing_cv_and_site_files_are_reported()
    {
        File.Delete(Path.Combine(_root, "cv.yml"));
        File.Delete(Path.Combine(_root, "site.yml"));

        var result = ContentLoader.Load(_root);

        var projectsPath = Path.Combine(_root, "projects");
        Assert.Equal(2, result.Errors.Count(e => e.File != projectsPath));
        Assert.Contains(result.Errors, e => e.File.EndsWith("cv.yml", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.File.EndsWith("site.yml", StringComparison.Ordinal));
    }

    [Fact]
    public void Errors_from_every_file_are_collected_and_name_the_project_file()
    {
        AddProject("alpha", "alpha", "year: abc");
        AddProject("beta", "beta", "order: x");

        var result = ContentLoader.Load(_root);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.File.Contains("alpha") && e.Field == "year");
        Assert.Contains(result.Errors, e => e.File.Contains("beta") && e.Field == "order");
        Assert.Empty(result.Store.Projects);
    }
}
