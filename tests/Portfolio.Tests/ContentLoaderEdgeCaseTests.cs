using System.Text;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Disk-level edge cases for <see cref="ContentLoader"/> (issue #16, criteria 4-6 and 11-13).</summary>
public sealed class ContentLoaderEdgeCaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-edge-" + Guid.NewGuid().ToString("N"));

    public ContentLoaderEdgeCaseTests()
    {
        Directory.CreateDirectory(_root);
        Write("site.yml", "name: N\ntagline: T\nintro: I\n");
        Write("cv.yml", "experience: []\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string relative, string text, Encoding? encoding = null)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
    }

    private static string Index(string slug, string title = "", string extra = "") =>
        $"---\ntitle: {(title == "" ? slug : title)}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\n{extra}\n---\nBody {slug}\n";

    private void AddProject(string folder, string slug, string title = "", string extra = "")
    {
        Write($"projects/{folder}/index.md", Index(slug, title, extra));
        Write($"projects/{folder}/cover.webp", "bytes");
    }

    // --- file encodings on disk -----------------------------------------------------------

    [Fact]
    public void Utf8_bom_and_crlf_files_load_cleanly()
    {
        var bom = new UTF8Encoding(true);
        Write("site.yml", "name: Åsa\r\ntagline: T\r\nintro: I\r\n", bom);
        Write("cv.yml", "experience:\r\n  - {title: T, organisation: O, place: P, start: 2020, end: Present}\r\n", bom);
        Write("projects/a/index.md", Index("a", extra: "year: 2024").Replace("\n", "\r\n"), bom);
        Write("projects/a/cover.webp", "bytes");

        var result = ContentLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Equal("Åsa", result.Store.Site.Name);
        Assert.Single(result.Store.Cv.Experience);
        Assert.Equal("Body a", result.Store.GetProject("a")!.Body);
        Assert.Equal(2024, result.Store.GetProject("a")!.Year);
    }

    [Fact]
    public void Unicode_titles_and_folder_names_load()
    {
        AddProject("spel-åäö", "spel-åäö", "Ärlig Spelare 🎮");

        var result = ContentLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Equal("Ärlig Spelare 🎮", result.Store.GetProject("spel-åäö")!.Title);
    }

    // --- folder handling ------------------------------------------------------------------

    [Fact]
    public void Underscore_folder_is_skipped_even_if_broken_or_empty()
    {
        Write("projects/_template/index.md", "this is not valid at all");
        Directory.CreateDirectory(Path.Combine(_root, "projects", "_empty"));
        Write("projects/_notes/readme.txt", "x");
        AddProject("real", "real");

        var result = ContentLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Equal(["real"], result.Store.Projects.Select(p => p.Slug));
    }

    [Fact]
    public void Template_with_the_same_slug_as_a_real_project_does_not_shadow_it()
    {
        AddProject("_template", "demo", "Template");
        AddProject("demo", "demo", "Real");

        var result = ContentLoader.Load(_root);

        Assert.Equal("Real", result.Store.GetProject("demo")!.Title);
    }

    [Fact]
    public void Loose_files_in_the_projects_folder_are_ignored()
    {
        Write("projects/README.md", "not a project");
        Write("projects/notes.txt", "x");
        AddProject("a", "a");

        var result = ContentLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Single(result.Store.Projects);
    }

    [Fact]
    public void Extra_files_next_to_index_are_ignored()
    {
        AddProject("a", "a");
        Write("projects/a/cover.webp", "bytes");
        Write("projects/a/extra.md", "---\nbroken");
        Write("projects/a/media/shot.png", "bytes");

        var result = ContentLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Single(result.Store.Projects);
    }

    [Fact]
    public void Extra_top_level_files_in_content_are_ignored()
    {
        Write("notes.txt", "x");
        Write("files/cv.pdf", "pdf");
        Directory.CreateDirectory(Path.Combine(_root, "projects"));

        Assert.Empty(ContentLoader.Load(_root).Errors);
    }

    [Fact]
    public void Missing_content_root_reports_errors_and_does_not_throw()
    {
        var result = ContentLoader.Load(Path.Combine(_root, "nope"));

        Assert.Empty(result.Store.Projects);
        Assert.Equal(3, result.Errors.Count);
        Assert.Null(result.Store.GetProject("x"));
    }

    [Fact]
    public void Draft_folder_without_index_is_still_reported()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects", "thesis"));

        var error = Assert.Single(ContentLoader.Load(_root).Errors);
        Assert.Contains("thesis", error.File);
    }

    [Fact]
    public void Empty_index_file_is_reported_naming_the_file()
    {
        Write("projects/a/index.md", "");

        var result = ContentLoader.Load(_root);

        var error = Assert.Single(result.Errors);
        Assert.EndsWith(Path.Combine("a", "index.md"), error.File);
        Assert.Empty(result.Store.Projects);
    }

    [Fact]
    public void Empty_cv_and_site_files_are_reported_and_the_store_still_works()
    {
        Write("cv.yml", "");
        Write("site.yml", "");
        AddProject("a", "a");

        var result = ContentLoader.Load(_root);

        Assert.Contains(result.Errors, e => e.File.EndsWith("cv.yml", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.File.EndsWith("site.yml", StringComparison.Ordinal));
        Assert.NotNull(result.Store.Cv);
        Assert.NotNull(result.Store.Site);
        Assert.Single(result.Store.Projects);
    }

    [Fact]
    public void Cv_and_site_field_errors_name_the_file_and_field_through_the_loader()
    {
        Write("site.yml", "tagline: T\nintro: I\n");
        Write("cv.yml", "experience:\n  - {organisation: O, place: P, start: 2020, end: 2021}\n");

        var errors = ContentLoader.Load(_root).Errors;

        Assert.Contains(errors, e => e.File.EndsWith("site.yml", StringComparison.Ordinal) && e.Field == "name");
        Assert.Contains(errors, e => e.File.EndsWith("cv.yml", StringComparison.Ordinal) && e.Field == "experience[0].title");
    }

    [Fact]
    public void Errors_are_reported_in_a_stable_order_site_cv_then_projects_by_folder_name()
    {
        Write("site.yml", "tagline: T\nintro: I\n");
        Write("cv.yml", "experience: foo\n");
        AddProject("b", "b", extra: "year: x");
        AddProject("a", "a", extra: "order: x");

        var files = ContentLoader.Load(_root).Errors.Select(e => Path.GetFileName(e.File.EndsWith("index.md", StringComparison.Ordinal) ? Path.GetDirectoryName(e.File)! : e.File)).ToList();

        Assert.Equal(["site.yml", "cv.yml", "a", "b"], files);
    }

    [Fact]
    public void One_broken_project_does_not_hide_the_good_ones()
    {
        AddProject("good", "good");
        Write("projects/bad/index.md", "---\ntitle: [oops\n---\n");

        var result = ContentLoader.Load(_root);

        Assert.Single(result.Errors);
        Assert.Equal(["good"], result.Store.Projects.Select(p => p.Slug));
    }

    // --- unreadable content never throws ---------------------------------------------------

    [Theory]
    [InlineData("cv.yml")]
    [InlineData("site.yml")]
    public void Directory_in_place_of_a_content_file_is_reported_naming_the_file(string name)
    {
        File.Delete(Path.Combine(_root, name));
        Directory.CreateDirectory(Path.Combine(_root, name));

        var result = ContentLoader.Load(_root);

        Assert.Contains(result.Errors, e => e.File.EndsWith(name, StringComparison.Ordinal));
    }

    [Fact]
    public void Directory_named_index_md_is_reported_naming_the_project_and_other_projects_still_load()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects", "bad", "index.md"));
        AddProject("good", "good");

        var result = ContentLoader.Load(_root);

        Assert.Contains(result.Errors, e => e.File.Contains("bad", StringComparison.Ordinal));
        Assert.Equal(["good"], result.Store.Projects.Select(p => p.Slug));
    }

    [Theory]
    [InlineData("cv.yml")]
    [InlineData("site.yml")]
    [InlineData("projects/bad/index.md")]
    public void Unreadable_file_is_reported_naming_the_file_instead_of_throwing(string relative)
    {
        var path = Path.Combine(_root, relative);
        if (!TryMakeUnreadable(path, directory: false))
        {
            return; // not Linux/macOS, or running as root: permissions cannot block reads here
        }

        try
        {
            AddProject("good", "good");
            var result = ContentLoader.Load(_root);

            Assert.Contains(result.Errors, e => e.File.EndsWith(relative.Replace('/', Path.DirectorySeparatorChar), StringComparison.Ordinal));
            Assert.Equal(["good"], result.Store.Projects.Select(p => p.Slug));
        }
        finally
        {
            Restore(path);
        }
    }

    [Fact]
    public void Unreadable_projects_folder_is_reported_instead_of_throwing()
    {
        AddProject("a", "a");
        var projects = Path.Combine(_root, "projects");
        if (!TryMakeUnreadable(projects, directory: true))
        {
            return;
        }

        try
        {
            var result = ContentLoader.Load(_root);

            Assert.Contains(result.Errors, e => e.File.EndsWith("projects", StringComparison.Ordinal));
        }
        finally
        {
            Restore(projects);
        }
    }

    private static bool TryMakeUnreadable(string path, bool directory)
    {
        if (OperatingSystem.IsWindows())
        {
            return false;
        }

        if (!directory)
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, path.EndsWith("index.md", StringComparison.Ordinal) ? Index("bad") : "name: N\ntagline: T\nintro: I\n");
            }
        }

        File.SetUnixFileMode(path, UnixFileMode.None);
        try
        {
            if (directory)
            {
                _ = Directory.EnumerateFileSystemEntries(path).FirstOrDefault();
            }
            else
            {
                using var _ = File.OpenRead(path);
            }
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }

        Restore(path); // permissions are not enforced (root): nothing to test
        return false;
    }

    private static void Restore(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.SetUnixFileMode(path, Directory.Exists(path)
            ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            : UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    // --- drafts and slugs -----------------------------------------------------------------

    [Fact]
    public void Draft_is_absent_from_list_and_lookup_but_a_visible_project_with_another_slug_stays()
    {
        AddProject("hidden", "hidden", extra: "draft: true");
        AddProject("shown", "shown");

        var store = ContentLoader.Load(_root).Store;

        Assert.Null(store.GetProject("hidden"));
        Assert.DoesNotContain(store.Projects, p => p.Slug == "hidden");
        Assert.NotNull(store.GetProject("shown"));
    }

    [Fact]
    public void Draft_sharing_a_slug_with_a_visible_project_does_not_hide_it()
    {
        AddProject("a-draft", "same", "Draft", "draft: true");
        AddProject("b-live", "same", "Live");

        var store = ContentLoader.Load(_root).Store;

        Assert.Equal("Live", store.GetProject("same")!.Title);
    }

    [Fact]
    public void Lookup_uses_the_slug_field_not_the_folder_name()
    {
        AddProject("folder-name", "slug-name");

        var store = ContentLoader.Load(_root).Store;

        Assert.NotNull(store.GetProject("slug-name"));
        Assert.Null(store.GetProject("folder-name"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("a ")]
    public void Lookup_is_exact_and_unknown_slugs_return_null(string slug)
    {
        AddProject("a", "a");

        Assert.Null(ContentLoader.Load(_root).Store.GetProject(slug));
    }

    [Fact]
    public void Duplicate_slugs_are_reported_and_lookup_returns_the_first_in_display_order()
    {
        AddProject("a", "dup", "Zed");
        AddProject("b", "dup", "Alpha");

        var result = ContentLoader.Load(_root);

        // Folders "a" and "b" both claim slug "dup": two slug-mismatch errors plus one separate duplicate error.
        Assert.Equal(3, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.Equal("slug", e.Field));
        Assert.Equal(2, result.Errors.Count(e => e.Message.Contains("must match the folder name", StringComparison.Ordinal)));
        var duplicate = Assert.Single(result.Errors, e => e.Message.Contains("duplicate", StringComparison.Ordinal));
        Assert.EndsWith("b/index.md", duplicate.File.Replace('\\', '/'));
        Assert.Equal(2, result.Store.Projects.Count);
        Assert.Equal("Alpha", result.Store.GetProject("dup")!.Title);
    }

    // --- ordering -------------------------------------------------------------------------

    [Fact]
    public void Title_ties_are_case_insensitive_and_fully_equal_titles_keep_folder_order()
    {
        AddProject("1", "s1", "beta");
        AddProject("2", "s2", "Alpha");
        AddProject("3", "s3", "alpha");
        AddProject("4", "s4", "ALPHA");

        var slugs = ContentLoader.Load(_root).Store.Projects.Select(p => p.Slug);

        Assert.Equal(["s2", "s3", "s4", "s1"], slugs);
    }

    [Fact]
    public void Negative_zero_and_positive_orders_sort_numerically_and_unset_goes_last()
    {
        AddProject("a", "a", "A", "order: 10");
        AddProject("b", "b", "B", "order: 0");
        AddProject("c", "c", "C", "order: -5");
        AddProject("d", "d", "D");
        AddProject("e", "e", "E", "order: 2147483647");

        var slugs = ContentLoader.Load(_root).Store.Projects.Select(p => p.Slug);

        Assert.Equal(["c", "b", "a", "d", "e"], slugs);
    }

    [Fact]
    public void Featured_without_order_still_precedes_non_featured_with_order()
    {
        AddProject("a", "a", "A", "order: 1");
        AddProject("b", "b", "B", "featured: true");

        Assert.Equal(["b", "a"], ContentLoader.Load(_root).Store.Projects.Select(p => p.Slug));
    }

    [Fact]
    public void Order_does_not_depend_on_folder_name()
    {
        AddProject("zzz", "z", "Z", "order: 1");
        AddProject("aaa", "a", "A", "order: 2");

        Assert.Equal(["z", "a"], ContentLoader.Load(_root).Store.Projects.Select(p => p.Slug));
    }

    [Fact]
    public void Draft_is_ignored_in_ordering_and_counts()
    {
        AddProject("a", "a", "A", "order: 2");
        AddProject("d", "d", "D", "order: 1\ndraft: true\nfeatured: true");

        Assert.Equal(["a"], ContentLoader.Load(_root).Store.Projects.Select(p => p.Slug));
    }
}
