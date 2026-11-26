using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

public class ProjectParserTests
{
    private const string Minimal = """
        ---
        title: Template
        slug: template
        tagline: One line.
        roles: [game designer]
        team: solo
        engine: Godot
        context: Personal project
        type: solo
        cover: cover.webp
        coverAlt: Cover art
        ---
        """;

    private static string Without(string field) =>
        string.Join('\n', Minimal.Split('\n').Where(l => !l.StartsWith(field + ":", StringComparison.Ordinal)));

    private static string With(string extraHeaderLines) =>
        Minimal.Replace("\n---", "\n" + extraHeaderLines + "\n---");

    [Fact]
    public void Parses_all_required_fields_and_defaults_optional_ones()
    {
        var result = ProjectParser.Parse("projects/template/index.md", Minimal + "\n\n## Overview\n\nHello.\n");

        Assert.Empty(result.Errors);
        var p = result.Project!;
        Assert.Equal("Template", p.Title);
        Assert.Equal("template", p.Slug);
        Assert.Equal(["game designer"], p.Roles);
        Assert.Equal("solo", p.Team);
        Assert.Equal(ProjectType.Solo, p.Type);
        Assert.Equal("cover.webp", p.Cover);
        Assert.Equal("## Overview\n\nHello.", p.Body);
        Assert.Null(p.Year);
        Assert.False(p.Draft);
        Assert.False(result.IsDraft);
    }

    [Fact]
    public void Size_defaults_to_full()
    {
        var result = ProjectParser.Parse("p/index.md", Minimal);

        Assert.Empty(result.Errors);
        Assert.Equal(ProjectSize.Full, result.Project!.Size);
    }

    [Theory]
    [InlineData("mini", ProjectSize.Mini)]
    [InlineData("Mini", ProjectSize.Mini)]
    [InlineData("full", ProjectSize.Full)]
    public void Size_is_parsed_case_insensitively(string value, ProjectSize expected)
    {
        var result = ProjectParser.Parse("p/index.md", With("size: " + value));

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Project!.Size);
    }

    [Theory]
    [InlineData("huge")]
    [InlineData("0")]
    [InlineData("\"\"")]
    public void Unknown_or_blank_size_is_an_error_naming_file_and_field(string value)
    {
        var result = ProjectParser.Parse("projects/x/index.md", With("size: " + value));

        var error = Assert.Single(result.Errors);
        Assert.Equal("projects/x/index.md", error.File);
        Assert.Equal("size", error.Field);
        Assert.Contains("full", error.Message, StringComparison.Ordinal);
        Assert.Contains("mini", error.Message, StringComparison.Ordinal);
        Assert.Null(result.Project);
    }

    [Theory]
    [InlineData("cover")]
    [InlineData("coverAlt")]
    public void Full_project_still_requires_cover_and_cover_alt(string field)
    {
        var result = ProjectParser.Parse("p/index.md", With("size: full").Replace("\n" + field + ":", "\nx" + field + ":", StringComparison.Ordinal));

        var error = Assert.Single(result.Errors);
        Assert.Equal(field, error.Field);
    }

    [Fact]
    public void Mini_project_does_not_need_cover_cover_alt_or_media()
    {
        var text = Without("cover");
        text = string.Join('\n', text.Split('\n').Where(l => !l.StartsWith("coverAlt:", StringComparison.Ordinal)));

        var result = ProjectParser.Parse("p/index.md", text.Replace("\n---", "\nsize: mini\n---"));

        Assert.Empty(result.Errors);
        var p = result.Project!;
        Assert.Equal(ProjectSize.Mini, p.Size);
        Assert.Null(p.Cover);
        Assert.Null(p.CoverAlt);
        Assert.Empty(p.Media);
    }

    [Fact]
    public void Mini_project_keeps_a_cover_and_media_when_set()
    {
        var result = ProjectParser.Parse("p/index.md", With("size: mini\nmedia:\n  - {kind: image, src: a.png, alt: x}"));

        Assert.Empty(result.Errors);
        Assert.Equal("cover.webp", result.Project!.Cover);
        Assert.Single(result.Project.Media);
    }

    [Fact]
    public void Parses_optional_fields_lists_media_and_links()
    {
        var header = """
            year: 2025
            order: 3
            featured: true
            tags: [Playtesting]
            highlights: ["Award: SGA 2025 nominee"]
            media:
              - {kind: youtube, src: abc123, alt: Trailer}
            links:
              - {label: itch.io, url: "https://x.itch.io/", kind: itch}
            """;
        var result = ProjectParser.Parse("f.md", With(header).Replace("team: solo", "team: 4").Replace("type: solo", "type: team"));

        Assert.Empty(result.Errors);
        var p = result.Project!;
        Assert.Equal("4", p.Team);
        Assert.Equal(2025, p.Year);
        Assert.Equal(3, p.Order);
        Assert.True(p.Featured);
        Assert.Equal(["Playtesting"], p.Tags);
        Assert.Equal(["Award: SGA 2025 nominee"], p.Highlights);
        Assert.Equal(MediaKind.Youtube, p.Media[0].Kind);
        Assert.Equal("Trailer", p.Media[0].Alt);
        Assert.Equal(LinkKind.Itch, p.Links[0].Kind);
        Assert.Equal("https://x.itch.io/", p.Links[0].Url);
    }

    [Fact]
    public void Handles_crlf_and_a_byte_order_mark()
    {
        var result = ProjectParser.Parse("f.md", "﻿" + Minimal.Replace("\n", "\r\n") + "\r\n\r\nBody\r\n");

        Assert.Empty(result.Errors);
        Assert.Equal("Body", result.Project!.Body);
    }

    [Theory]
    [InlineData("title")]
    [InlineData("slug")]
    [InlineData("tagline")]
    [InlineData("roles")]
    [InlineData("team")]
    [InlineData("engine")]
    [InlineData("context")]
    [InlineData("type")]
    [InlineData("cover")]
    [InlineData("coverAlt")]
    public void Missing_required_field_is_reported_with_file_and_field(string field)
    {
        var result = ProjectParser.Parse("projects/x/index.md", Without(field));

        Assert.Null(result.Project);
        var error = Assert.Single(result.Errors);
        Assert.Equal("projects/x/index.md", error.File);
        Assert.Equal(field, error.Field);
        Assert.Contains("projects/x/index.md", error.ToString());
        Assert.Contains(field, error.ToString());
    }

    [Fact]
    public void Blank_required_value_counts_as_missing()
    {
        var result = ProjectParser.Parse("f.md", Minimal.Replace("title: Template", "title: \"  \""));

        Assert.Equal("title", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("year: abc", "year")]
    [InlineData("order: 1.5", "order")]
    [InlineData("featured: maybe", "featured")]
    [InlineData("draft: 7", "draft")]
    [InlineData("tags: oops", "tags")]
    public void Wrong_value_type_is_reported(string line, string field)
    {
        var result = ProjectParser.Parse("f.md", With(line));

        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Unknown_type_is_reported()
    {
        var result = ProjectParser.Parse("f.md", Minimal.Replace("type: solo", "type: weird"));

        var error = Assert.Single(result.Errors);
        Assert.Equal("type", error.Field);
        Assert.Contains("weird", error.Message);
    }

    [Fact]
    public void Unknown_link_and_media_kinds_are_reported_with_their_index()
    {
        var header = """
            media:
              - {kind: image, src: a.png, alt: A}
              - {kind: hologram, src: b.png, alt: B}
            links:
              - {label: ok, url: "https://a.b", kind: itch}
              - {label: bad, url: "https://a.b", kind: myspace}
            """;
        var result = ProjectParser.Parse("f.md", With(header));

        Assert.Contains(result.Errors, e => e.Field == "media[1].kind");
        Assert.Contains(result.Errors, e => e.Field == "links[1].kind");
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void Missing_link_field_is_reported_with_its_index()
    {
        var result = ProjectParser.Parse("f.md", With("links:\n  - {label: itch.io, kind: itch}"));

        Assert.Equal("links[0].url", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void All_errors_are_collected_not_just_the_first()
    {
        var result = ProjectParser.Parse("f.md", Without("title").Replace("type: solo", "type: weird"));

        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void Draft_is_flagged_and_its_other_fields_are_not_checked()
    {
        var result = ProjectParser.Parse("f.md", "---\ntitle: Thesis\ndraft: true\n---\nTBD");

        Assert.True(result.IsDraft);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("no header at all")]
    [InlineData("---\ntitle: x\nno closing marker")]
    [InlineData("---\ntitle: [unclosed\n---\n")]
    [InlineData("---\n- just\n- a list\n---\n")]
    [InlineData("")]
    public void Broken_header_is_reported_against_the_file(string text)
    {
        var result = ProjectParser.Parse("projects/x/index.md", text);

        Assert.Null(result.Project);
        var error = Assert.Single(result.Errors);
        Assert.Equal("projects/x/index.md", error.File);
    }
}
