using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Validation;

namespace Portfolio.Tests;

public class ContentValidatorTests
{
    private static Project Make(string slug = "alpha", string folder = "alpha", string team = "solo", ProjectType type = ProjectType.Solo,
        string? cover = "cover.webp", IReadOnlyList<ProjectMedia>? media = null, ProjectSize size = ProjectSize.Full) => new()
        {
            Title = "T",
            Slug = slug,
            Tagline = "t",
            Roles = ["programmer"],
            Team = team,
            Engine = "e",
            Context = "c",
            Type = type,
            Cover = cover,
            CoverAlt = cover is null ? null : "a",
            Size = size,
            Body = "",
            Folder = folder,
            Media = media ?? [],
        };

    private static ProjectSource Source(Project p) => new($"/c/projects/{p.Folder}/index.md", $"/c/projects/{p.Folder}", p);

    private static IReadOnlyList<Portfolio.Web.Content.Parsing.ContentError> Run(Func<string, bool>? exists = null, params Project[] projects) =>
        ContentValidator.ValidateProjects(projects.Select(Source).ToList(), exists ?? (_ => true));

    [Fact]
    public void A_valid_project_has_no_errors() => Assert.Empty(Run(null, Make()));

    [Fact]
    public void Slug_must_equal_folder()
    {
        var error = Assert.Single(Run(null, Make(slug: "beta", folder: "alpha")));

        Assert.Equal("/c/projects/alpha/index.md", error.File);
        Assert.Equal("slug", error.Field);
        Assert.Contains("alpha", error.Message);
    }

    [Fact]
    public void Duplicate_slug_is_reported_on_the_later_project_and_names_the_first_file()
    {
        // Folder differs from slug in the second, so only the duplicate check is under test for the second entry.
        var errors = Run(null, Make("alpha", "alpha"), Make("alpha", "alpha-copy"));

        var dup = Assert.Single(errors, e => e.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("slug", dup.Field);
        Assert.Equal("/c/projects/alpha-copy/index.md", dup.File);
        Assert.Contains("/c/projects/alpha/index.md", dup.Message);
    }

    [Fact]
    public void Solo_type_requires_team_solo()
    {
        var error = Assert.Single(Run(null, Make(team: "4", type: ProjectType.Solo)));

        Assert.Equal("team", error.Field);
        Assert.Contains("solo", error.Message);
    }

    [Theory]
    [InlineData("4", ProjectType.Team)]
    [InlineData("solo", ProjectType.Team)]
    [InlineData("12", ProjectType.Mod)]
    [InlineData("solo", ProjectType.Thesis)]
    public void Other_types_accept_solo_or_a_number(string team, ProjectType type) =>
        Assert.Empty(Run(null, Make(team: team, type: type)));

    [Theory]
    [InlineData("many")]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("1.5")]
    public void Team_must_be_solo_or_a_positive_whole_number(string team)
    {
        var error = Assert.Single(Run(null, Make(team: team, type: ProjectType.Team)));

        Assert.Equal("team", error.Field);
    }

    [Fact]
    public void Missing_cover_file_is_reported()
    {
        var error = Assert.Single(Run(p => !p.EndsWith("cover.webp", StringComparison.Ordinal), Make()));

        Assert.Equal("cover", error.Field);
        Assert.Contains("cover.webp", error.Message);
    }

    [Fact]
    public void Missing_media_file_is_reported_with_its_index()
    {
        var media = new[]
        {
            new ProjectMedia { Kind = MediaKind.Image, Src = "ok.png", Alt = "a" },
            new ProjectMedia { Kind = MediaKind.Gif, Src = "gone.gif", Alt = "a" },
        };

        var error = Assert.Single(Run(p => !p.EndsWith("gone.gif", StringComparison.Ordinal), Make(media: media)));

        Assert.Equal("media[1].src", error.Field);
    }

    [Fact]
    public void Mini_project_without_cover_or_media_is_valid() =>
        Assert.Empty(Run(null, Make(cover: null, size: ProjectSize.Mini)));

    [Fact]
    public void Mini_project_with_a_missing_cover_file_is_still_an_error()
    {
        var error = Assert.Single(Run(_ => false, Make(size: ProjectSize.Mini)));

        Assert.Equal("cover", error.Field);
    }

    [Fact]
    public void Mini_project_with_a_missing_media_file_is_still_an_error()
    {
        var media = new[] { new ProjectMedia { Kind = MediaKind.Image, Src = "gone.png", Alt = "a" } };

        var error = Assert.Single(Run(p => !p.EndsWith("gone.png", StringComparison.Ordinal), Make(cover: null, media: media, size: ProjectSize.Mini)));

        Assert.Equal("media[0].src", error.Field);
    }

    [Fact]
    public void Youtube_media_src_is_not_checked_as_a_file()
    {
        var media = new[] { new ProjectMedia { Kind = MediaKind.Youtube, Src = "https://www.youtube.com/watch?v=dQw4w9WgXcQ", Alt = "a" } };

        Assert.Empty(Run(_ => true, Make(media: media)));
    }

    [Theory]
    [InlineData("http://www.youtube.com/watch?v=abc")]
    [InlineData("javascript:alert(1)")]
    [InlineData("trailer.mp4")]
    [InlineData("dQw4w9WgXcQ")]
    [InlineData("")]
    [InlineData("   ")]
    public void Youtube_media_src_must_be_an_absolute_https_url(string src)
    {
        var media = new[] { new ProjectMedia { Kind = MediaKind.Image, Src = "ok.png", Alt = "a" }, new ProjectMedia { Kind = MediaKind.Youtube, Src = src, Alt = "a" } };

        var error = Assert.Single(Run(_ => true, Make(media: media)));

        Assert.Equal("media[1].src", error.Field);
        Assert.Contains("https://", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("../other/cover.webp")]
    [InlineData("/etc/passwd")]
    [InlineData("sub/../../x.png")]
    public void Cover_must_stay_inside_the_project_folder(string cover)
    {
        var error = Assert.Single(Run(null, Make(cover: cover)));

        Assert.Equal("cover", error.Field);
    }

    [Theory]
    [InlineData("_x/a.png")]
    [InlineData("./cover.png")]
    [InlineData(".hidden/a.png")]
    [InlineData("a//b.png")]
    [InlineData("img/./sub/../c.webp")]
    public void Cover_with_a_segment_the_media_provider_would_refuse_is_an_error(string cover)
    {
        var error = Assert.Single(Run(_ => true, Make(cover: cover)));

        Assert.Equal("cover", error.Field);
        Assert.Contains("must be a file inside the project folder", error.Message);
    }

    [Theory]
    [InlineData("_x/a.png")]
    [InlineData("./a.png")]
    [InlineData(".hidden/a.png")]
    [InlineData("a//b.png")]
    public void Media_src_with_a_segment_the_media_provider_would_refuse_is_an_error(string src)
    {
        var media = new[] { new ProjectMedia { Kind = MediaKind.Image, Src = src, Alt = "a" } };

        var error = Assert.Single(Run(_ => true, Make(media: media)));

        Assert.Equal("media[0].src", error.Field);
        Assert.Contains("must be a file inside the project folder", error.Message);
    }

    [Fact]
    public void Every_problem_is_returned_not_just_the_first()
    {
        var errors = Run(_ => false, Make(slug: "x", folder: "alpha", team: "4"));

        Assert.Equal(["slug", "team", "cover"], errors.Select(e => e.Field).ToArray());
    }

    [Theory]
    [InlineData("cover.svg")]
    [InlineData("cover.avif")]
    [InlineData("cover")]
    [InlineData("cover.png.txt")]
    public void Cover_with_an_extension_the_media_provider_does_not_serve_is_an_error(string cover)
    {
        var error = Assert.Single(Run(null, Make(cover: cover)));

        Assert.Equal("cover", error.Field);
        Assert.Contains(".webp", error.Message);
    }

    [Theory]
    [InlineData("a.WEBP")]
    [InlineData("a.Jpg")]
    [InlineData("a.jpeg")]
    [InlineData("a.PNG")]
    [InlineData("a.gif")]
    public void Every_served_extension_is_accepted_case_insensitively(string cover) =>
        Assert.Empty(Run(null, Make(cover: cover)));

    [Fact]
    public void Media_src_with_an_unserved_extension_is_an_error_naming_the_item()
    {
        var media = new List<ProjectMedia>
        {
            new() { Kind = MediaKind.Image, Src = "ok.png", Alt = "a" },
            new() { Kind = MediaKind.Image, Src = "bad.svg", Alt = "a" },
        };

        var error = Assert.Single(Run(null, Make(media: media)));

        Assert.Equal("media[1].src", error.Field);
    }

    [Theory]
    [InlineData(MediaKind.Video, "clip.png")]
    [InlineData(MediaKind.Video, "clip.webp")]
    [InlineData(MediaKind.Video, "clip.gif")]
    [InlineData(MediaKind.Image, "clip.mp4")]
    [InlineData(MediaKind.Gif, "clip.MP4")]
    public void Media_kind_must_match_the_file_type(MediaKind kind, string src)
    {
        var media = new[] { new ProjectMedia { Kind = kind, Src = src, Alt = "a" } };

        var error = Assert.Single(Run(null, Make(media: media)));

        Assert.Equal("media[0].src", error.Field);
        Assert.Contains(src, error.Message);
    }

    [Theory]
    [InlineData(MediaKind.Video, "clip.mp4")]
    [InlineData(MediaKind.Video, "clip.MP4")]
    [InlineData(MediaKind.Image, "shot.webp")]
    [InlineData(MediaKind.Gif, "anim.gif")]
    public void Media_kind_matching_the_file_type_is_accepted(MediaKind kind, string src)
    {
        var media = new[] { new ProjectMedia { Kind = kind, Src = src, Alt = "a" } };

        Assert.Empty(Run(null, Make(media: media)));
    }

    [Fact]
    public void Cover_must_not_be_a_video()
    {
        var error = Assert.Single(Run(null, Make(cover: "cover.mp4")));

        Assert.Equal("cover", error.Field);
        Assert.Contains("cover.mp4", error.Message);
    }
}
