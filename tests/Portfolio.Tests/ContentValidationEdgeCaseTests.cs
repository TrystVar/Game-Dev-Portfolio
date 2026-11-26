using Portfolio.Web.Content.Parsing;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>Real-file-system checks for startup validation (issue #18): URLs, team sizes, paths, aggregation and ordering.</summary>
public sealed class ContentValidationEdgeCaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-validate-" + Guid.NewGuid().ToString("N"));

    public ContentValidationEdgeCaseTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string P(string rel) => Path.Combine(_root, rel);

    private void Write(string rel, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(P(rel))!);
        File.WriteAllText(P(rel), text);
    }

    private void Basics(string site = "name: N\ntagline: T\nintro: I\n", string cv = "experience: []\n")
    {
        Write("site.yml", site);
        Write("cv.yml", cv);
        Directory.CreateDirectory(P("projects"));
    }

    private void Project(string folder, string slug = "", string team = "solo", string type = "solo", string extra = "",
        string cover = "cover.webp", bool coverFile = true, bool draft = false)
    {
        slug = slug.Length == 0 ? folder : slug;
        Write($"projects/{folder}/index.md",
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: [programmer]\nteam: {team}\nengine: Godot\ncontext: c\ntype: {type}\ncover: \"{cover}\"\ncoverAlt: a\ndraft: {(draft ? "true" : "false")}\n{extra}\n---\nBody\n");
        if (coverFile)
        {
            Write($"projects/{folder}/cover.webp", "x");
        }
    }

    private IReadOnlyList<ContentError> Errors() => ContentLoader.Load(_root).Errors;

    private static string Links(string url) => $"links:\n  - {{label: x, url: \"{url}\", kind: itch}}";

    // --- URLs ---

    [Theory]
    [InlineData("http://x.test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:a@b.test")]
    [InlineData("ftp://x.test")]
    [InlineData("//x.test/a")]
    [InlineData("x.test/a")]
    [InlineData("https://")]
    [InlineData("data:text/html,hi")]
    public void Non_https_project_link_is_rejected_naming_file_and_field(string url)
    {
        Basics();
        Project("alpha", extra: Links(url));

        var error = Assert.Single(Errors());

        Assert.Equal(P("projects/alpha/index.md"), error.File);
        Assert.Equal("links[0].url", error.Field);
    }

    [Theory]
    [InlineData("https://x.test")]
    [InlineData("HTTPS://X.TEST/Path")]
    [InlineData("Https://x.test:8443/a?b=c#d")]
    public void Https_links_are_accepted_whatever_the_scheme_case(string url)
    {
        Basics();
        Project("alpha", extra: Links(url));

        Assert.Empty(Errors());
    }

    [Fact]
    public void Scheme_without_slashes_is_not_an_https_url()
    {
        Basics();
        Project("alpha", extra: Links("https:example.com"));

        Assert.Contains(Errors(), e => e.Field == "links[0].url");
    }

    [Fact]
    public void Http_social_link_in_site_yml_names_site_yml_and_field()
    {
        Basics(site: "name: N\ntagline: T\nintro: I\nsocial:\n  - {label: a, url: \"https://ok.test\", kind: github}\n  - {label: b, url: \"http://bad.test\", kind: github}\n");

        var error = Assert.Single(Errors());

        Assert.Equal(P("site.yml"), error.File);
        Assert.Equal("social[1].url", error.Field);
    }

    [Fact]
    public void Unknown_link_and_media_kinds_name_their_index()
    {
        Basics();
        Project("alpha", extra: "links:\n  - {label: x, url: \"https://x.test\", kind: bogus}\nmedia:\n  - {kind: hologram, src: cover.webp, alt: a}");

        var errors = Errors();

        Assert.Contains(errors, e => e.Field == "links[0].kind");
        Assert.Contains(errors, e => e.Field == "media[0].kind");
    }

    // --- team ---

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2.5")]
    [InlineData("+3")]
    [InlineData("99999999999")]
    [InlineData("SOLO")]
    public void Bad_team_value_is_rejected_on_field_team(string team)
    {
        Basics();
        Project("alpha", team: team, type: "team");

        var error = Assert.Single(Errors());

        Assert.Equal("team", error.Field);
        Assert.Equal(P("projects/alpha/index.md"), error.File);
    }

    [Theory]
    [InlineData("1", "team")]
    [InlineData("solo", "team")]
    [InlineData("25", "mod")]
    [InlineData("solo", "thesis")]
    public void Good_team_value_is_accepted(string team, string type)
    {
        Basics();
        Project("alpha", team: team, type: type);

        Assert.Empty(Errors());
    }

    [Fact]
    public void Solo_type_with_a_number_is_rejected()
    {
        Basics();
        Project("alpha", team: "1", type: "solo");

        Assert.Equal("team", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Missing_team_is_reported_once_by_the_parser()
    {
        Basics();
        Write("projects/alpha/index.md", "---\ntitle: a\nslug: alpha\ntagline: t\nroles: [programmer]\nengine: e\ncontext: c\ntype: team\ncover: cover.webp\ncoverAlt: a\n---\n");
        Write("projects/alpha/cover.webp", "x");

        var error = Assert.Single(Errors());

        Assert.Equal("team", error.Field);
    }

    // --- slug ---

    [Theory]
    [InlineData("Alpha")]
    [InlineData("beta")]
    public void Slug_must_match_folder_exactly(string slug)
    {
        Basics();
        Project("alpha", slug: slug);

        Assert.Equal("slug", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Three_way_duplicate_slug_names_the_first_file_in_both_later_errors()
    {
        Basics();
        Project("alpha");
        Project("beta", slug: "alpha");
        Project("gamma", slug: "alpha");

        var dups = Errors().Where(e => e.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)).ToList();

        Assert.Equal(2, dups.Count);
        Assert.All(dups, d => Assert.Contains(P("projects/alpha/index.md"), d.Message));
        Assert.Equal([P("projects/beta/index.md"), P("projects/gamma/index.md")], dups.Select(d => d.File).ToArray());
    }

    // --- cover and media paths ---

    [Theory]
    [InlineData("../beta/cover.webp")]
    [InlineData("sub/../../beta/cover.webp")]
    public void Cover_escaping_the_folder_is_rejected_even_when_the_target_exists(string cover)
    {
        Basics();
        Project("alpha", cover: cover, coverFile: false);
        Project("beta");

        var error = Assert.Single(Errors());

        Assert.Equal("cover", error.Field);
        Assert.Equal(P("projects/alpha/index.md"), error.File);
    }

    [Fact]
    public void Absolute_cover_path_is_rejected_even_when_the_file_exists()
    {
        Basics();
        Project("beta");
        Project("alpha", cover: P("projects/beta/cover.webp"), coverFile: false);

        Assert.Equal("cover", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Cover_in_a_subfolder_is_accepted()
    {
        Basics();
        Project("alpha", cover: "img/sub/c.webp", coverFile: false);
        Write("projects/alpha/img/sub/c.webp", "x");

        Assert.Empty(Errors());
    }

    [Fact]
    public void Cover_that_is_a_directory_is_reported_missing()
    {
        Basics();
        Project("alpha", cover: "img", coverFile: false);
        Directory.CreateDirectory(P("projects/alpha/img"));

        Assert.Equal("cover", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Cover_symlink_pointing_outside_the_project_folder_is_rejected()
    {
        Basics();
        Project("alpha", coverFile: false);
        Write("outside/secret.webp", "x");
        File.CreateSymbolicLink(P("projects/alpha/cover.webp"), P("outside/secret.webp"));

        var error = Assert.Single(Errors());

        Assert.Equal("cover", error.Field);
    }

    [Fact]
    public void Cover_symlink_pointing_inside_the_project_folder_is_also_rejected()
    {
        Basics();
        Project("alpha", coverFile: false);
        Write("projects/alpha/real.webp", "x");
        File.CreateSymbolicLink(P("projects/alpha/cover.webp"), P("projects/alpha/real.webp"));

        Assert.Equal("cover", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Projects_path_that_is_a_file_is_a_startup_error_naming_it()
    {
        Basics();
        Directory.Delete(P("projects"));
        Write("projects", "not a folder");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Contains("projects", ex.Message);
        Assert.Contains("must be a folder", ex.Message);
    }

    [Fact]
    public void Cover_file_names_are_case_sensitive_on_linux()
    {
        if (!OperatingSystem.IsLinux())
        {
            return; // The container runs Linux; other file systems may be case-insensitive.
        }

        Basics();
        Project("alpha", cover: "Cover.WEBP", coverFile: false);
        Write("projects/alpha/cover.webp", "x");

        Assert.Equal("cover", Assert.Single(Errors()).Field);
    }

    [Fact]
    public void Media_files_are_checked_by_index_and_youtube_ids_are_not()
    {
        Basics();
        Project("alpha", extra: "media:\n  - {kind: image, src: ok.png, alt: a}\n  - {kind: video, src: gone.mp4, alt: a}\n  - {kind: youtube, src: dQw4w9WgXcQ, alt: a}\n  - {kind: gif, src: ../x.gif, alt: a}");
        Write("projects/alpha/ok.png", "x");

        var errors = Errors();

        Assert.Equal(["media[1].src", "media[3].src"], errors.Select(e => e.Field).ToArray());
    }

    // --- drafts, underscore folders, missing index ---

    [Fact]
    public void Drafts_are_not_validated_beyond_parsing_and_do_not_collide_on_slug()
    {
        Basics();
        Project("alpha");
        Project("wip", slug: "alpha", team: "banana", coverFile: false, draft: true);

        Assert.Empty(Errors());
    }

    [Fact]
    public void Underscore_folders_are_skipped_even_when_broken()
    {
        Basics();
        Write("projects/_template/index.md", "not a project");
        Project("alpha");

        Assert.Empty(Errors());
    }

    [Fact]
    public void Folder_without_index_md_names_the_folder()
    {
        Basics();
        Directory.CreateDirectory(P("projects/alpha"));

        var error = Assert.Single(Errors());

        Assert.Equal(P("projects/alpha"), error.File);
    }

    // --- aggregation and ordering ---

    [Fact]
    public void Errors_from_site_cv_and_projects_are_all_in_one_message_in_a_stable_order()
    {
        Basics(site: "tagline: T\nintro: I\n", cv: "experience: 3\n");
        Project("beta", team: "0", type: "team");
        Project("alpha", slug: "zzz");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        var text = ex.Message;
        var site = text.IndexOf(P("site.yml"), StringComparison.Ordinal);
        var cv = text.IndexOf(P("cv.yml"), StringComparison.Ordinal);
        var alpha = text.IndexOf(P("projects/alpha/index.md"), StringComparison.Ordinal);
        var beta = text.IndexOf(P("projects/beta/index.md"), StringComparison.Ordinal);
        Assert.True(site >= 0 && site < cv && cv < alpha && alpha < beta, text);
        Assert.Contains($"{ex.Errors.Count} error(s)", text);
        Assert.Equal(ex.Errors.Count, text.Split('\n').Count(l => l.StartsWith("  - ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Same_content_gives_the_same_errors_in_the_same_order_every_time()
    {
        Basics();
        Project("c", slug: "x", team: "0", type: "team");
        Project("a", slug: "y", team: "abc", type: "team");

        Assert.Equal(Errors().Select(e => e.ToString()), Errors().Select(e => e.ToString()));
    }

    // --- startup gate ---

    [Fact]
    public void Missing_projects_folder_with_site_present_but_cv_missing_fails_naming_both()
    {
        Write("site.yml", "name: N\ntagline: T\nintro: I\n");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Equal(2, ex.Errors.Count);
        Assert.Contains(ex.Errors, e => e.File == P("projects"));
        Assert.Contains(ex.Errors, e => e.File == P("cv.yml"));
    }

    [Fact]
    public void Empty_projects_folder_with_only_site_yml_names_the_missing_cv()
    {
        Write("site.yml", "name: N\ntagline: T\nintro: I\n");
        Directory.CreateDirectory(P("projects"));

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        var error = Assert.Single(ex.Errors);
        Assert.Equal(P("cv.yml"), error.File);
    }

    [Fact]
    public void Empty_projects_folder_with_only_cv_yml_names_the_missing_site()
    {
        Write("cv.yml", "experience: []\n");
        Directory.CreateDirectory(P("projects"));

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Equal(P("site.yml"), Assert.Single(ex.Errors).File);
    }

    [Fact]
    public void Exception_keeps_the_error_objects()
    {
        Basics();
        Project("alpha", team: "0", type: "team");

        var ex = Assert.Throws<ContentValidationException>(() => ContentStartup.LoadOrThrow(_root));

        Assert.Equal("team", Assert.Single(ex.Errors).Field);
    }
}
