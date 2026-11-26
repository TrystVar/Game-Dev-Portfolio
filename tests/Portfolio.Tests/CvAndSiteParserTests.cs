using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

public class CvAndSiteParserTests
{
    private const string Cv = """
        experience:
          - title: Developer
            organisation: Studio
            place: Stockholm
            start: 2024-03
            end: Present
            note: Current
            points: [Built things]
            tags: [Godot]
          - title: Intern
            organisation: Other
            place: Oslo
            start: 2022
            end: 2023
        education:
          - {title: BSc, organisation: Uni, place: Town, start: 2019, end: 2022}
        skills:
          - group: Programming
            items: [C#, GDScript]
        languages:
          - {name: English, level: IELTS 8.5}
        """;

    [Fact]
    public void Cv_parses_in_file_order_and_keeps_dates_as_raw_text()
    {
        var result = CvParser.Parse("cv.yml", Cv);

        Assert.Empty(result.Errors);
        var cv = result.Value!;
        Assert.Equal(["Developer", "Intern"], cv.Experience.Select(e => e.Title));
        Assert.Equal("2024-03", cv.Experience[0].Start);
        Assert.Equal("Present", cv.Experience[0].End);
        Assert.Equal("2022", cv.Experience[1].Start);
        Assert.Equal("Current", cv.Experience[0].Note);
        Assert.Null(cv.Experience[1].Note);
        Assert.Equal(["Built things"], cv.Experience[0].Points);
        Assert.Single(cv.Education);
        Assert.Equal(["C#", "GDScript"], cv.Skills[0].Items);
        Assert.Equal("IELTS 8.5", cv.Languages[0].Level);
    }

    [Fact]
    public void Cv_sections_are_all_optional()
    {
        var result = CvParser.Parse("cv.yml", "experience: []\n");

        Assert.Empty(result.Errors);
        Assert.Empty(result.Value!.Education);
    }

    [Theory]
    [InlineData("title", "experience[0].title")]
    [InlineData("organisation", "experience[0].organisation")]
    [InlineData("start", "experience[0].start")]
    [InlineData("end", "experience[0].end")]
    public void Cv_entry_missing_required_field_is_reported(string field, string expected)
    {
        var yaml = "experience:\n  - {title: T, organisation: O, place: P, start: 2020, end: 2021}\n"
            .Replace(field + ":", "x:", StringComparison.Ordinal);
        var result = CvParser.Parse("cv.yml", yaml);

        var error = Assert.Single(result.Errors);
        Assert.Equal("cv.yml", error.File);
        Assert.Equal(expected, error.Field);
    }

    [Fact]
    public void Cv_syntax_error_is_reported_against_the_file()
    {
        var result = CvParser.Parse("cv.yml", "experience: [unclosed");

        Assert.Null(result.Value);
        Assert.Equal("cv.yml", Assert.Single(result.Errors).File);
    }

    private const string Site = """
        name: Parsa Fadaeikhedmat
        tagline: Game developer
        intro: Hello.
        nav:
          - {label: Projects, path: /}
          - {label: CV, path: /cv}
        social:
          - {label: LinkedIn, url: "https://www.linkedin.com/in/x/", kind: website}
        """;

    [Fact]
    public void Site_parses_all_fields()
    {
        var result = SiteParser.Parse("site.yml", Site);

        Assert.Empty(result.Errors);
        var s = result.Value!;
        Assert.Equal("Game developer", s.Tagline);
        Assert.Equal(["/", "/cv"], s.Nav.Select(n => n.Path));
        Assert.Equal(LinkKind.Website, s.Social[0].Kind);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("tagline")]
    [InlineData("intro")]
    public void Site_missing_required_field_is_reported(string field)
    {
        var yaml = string.Join('\n', Site.Split('\n').Where(l => !l.StartsWith(field + ":", StringComparison.Ordinal)));
        var result = SiteParser.Parse("site.yml", yaml);

        var error = Assert.Single(result.Errors);
        Assert.Equal("site.yml", error.File);
        Assert.Equal(field, error.Field);
    }

    [Fact]
    public void Site_unknown_social_kind_and_missing_nav_label_are_reported()
    {
        var yaml = Site.Replace("kind: website", "kind: nope").Replace("{label: CV, path: /cv}", "{path: /cv}");
        var result = SiteParser.Parse("site.yml", yaml);

        Assert.Contains(result.Errors, e => e.Field == "social[0].kind");
        Assert.Contains(result.Errors, e => e.Field == "nav[1].label");
    }

    [Fact]
    public void Site_summary_is_read_and_trimmed()
    {
        var result = SiteParser.Parse("site.yml", Site + "\nsummary: \"  Hello there.  \"");

        Assert.Empty(result.Errors);
        Assert.Equal("Hello there.", result.Value!.Summary);
    }

    [Fact]
    public void Site_summary_is_optional()
    {
        var result = SiteParser.Parse("site.yml", Site);

        Assert.Empty(result.Errors);
        Assert.Null(result.Value!.Summary);
    }

    [Theory]
    [InlineData("summary:")]
    [InlineData("summary: \"\"")]
    [InlineData("summary: \"   \"")]
    public void Site_blank_summary_counts_as_absent(string line)
    {
        var result = SiteParser.Parse("site.yml", Site + "\n" + line);

        Assert.Empty(result.Errors);
        Assert.Null(result.Value!.Summary);
    }

    [Theory]
    [InlineData("summary: [a, b]")]
    [InlineData("summary: {a: b}")]
    public void Site_summary_with_wrong_type_is_reported(string line)
    {
        var result = SiteParser.Parse("site.yml", Site + "\n" + line);

        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal("site.yml", error.File);
        Assert.Equal("summary", error.Field);
    }
}
