using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

/// <summary>Failure paths and edge cases for the three parsers (issue #16, acceptance criteria 1-3 and 7-12).</summary>
public class ParserEdgeCaseTests
{
    private const string Fields =
        "title: T\nslug: t\ntagline: x\nroles: [dev]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: c.webp\ncoverAlt: a";

    private static string Doc(string extra = "", string body = "") =>
        $"---\n{Fields}\n{extra}\n---\n{body}";

    // --- header splitting and body -------------------------------------------------

    [Fact]
    public void Empty_header_between_fences_is_an_error_not_an_exception()
    {
        var result = ProjectParser.Parse("f.md", "---\n---\nbody");

        Assert.Null(result.Project);
        Assert.Equal("f.md", Assert.Single(result.Errors).File);
    }

    [Fact]
    public void Header_that_is_a_bare_scalar_is_reported()
    {
        var result = ProjectParser.Parse("f.md", "---\njust text\n---\n");

        Assert.Null(result.Project);
        Assert.Equal("f.md", Assert.Single(result.Errors).File);
    }

    [Fact]
    public void Body_keeps_horizontal_rules_and_code_fences_verbatim()
    {
        var body = "Intro\n\n---\n\nMore\n\n```csharp\nvar x = 1;\n```";
        var result = ProjectParser.Parse("f.md", Doc(body: body));

        Assert.Empty(result.Errors);
        Assert.Equal(body, result.Project!.Body);
    }

    [Fact]
    public void Empty_body_is_an_empty_string()
    {
        var result = ProjectParser.Parse("f.md", Doc());

        Assert.Empty(result.Errors);
        Assert.Equal(string.Empty, result.Project!.Body);
    }

    [Fact]
    public void Body_keeps_the_indentation_of_its_first_content_line()
    {
        var result = ProjectParser.Parse("f.md", Doc(body: "\n\n    code line\n\ntext\n\n"));

        Assert.Empty(result.Errors);
        Assert.Equal("    code line\n\ntext", result.Project!.Body);
    }

    [Fact]
    public void Body_keeps_first_line_indentation_after_a_whitespace_only_line()
    {
        var result = ProjectParser.Parse("f.md", Doc(body: "  \n\t\n    code line\n\ntext\n"));

        Assert.Empty(result.Errors);
        Assert.Equal("    code line\n\ntext", result.Project!.Body);
    }

    [Fact]
    public void Crlf_body_is_normalised_to_lf_internally()
    {
        var text = Doc(body: "Line one\n\nLine two").Replace("\n", "\r\n");
        var result = ProjectParser.Parse("f.md", text);

        Assert.Empty(result.Errors);
        Assert.DoesNotContain('\r', result.Project!.Body);
        Assert.Equal("Line one\n\nLine two", result.Project.Body);
    }

    [Fact]
    public void Fence_with_trailing_spaces_is_accepted()
    {
        var result = ProjectParser.Parse("f.md", $"---  \n{Fields}\n---  \nHi");

        Assert.Empty(result.Errors);
        Assert.Equal("Hi", result.Project!.Body);
    }

    [Fact]
    public void Four_dashes_is_not_a_fence()
    {
        var result = ProjectParser.Parse("f.md", $"----\n{Fields}\n----\n");

        Assert.Null(result.Project);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Unicode_text_round_trips_in_header_and_body()
    {
        var text = Doc(body: "Räksmörgås, 日本語, 🎮").Replace("title: T", "title: Åsa's Spël ✨");
        var result = ProjectParser.Parse("f.md", text);

        Assert.Empty(result.Errors);
        Assert.Equal("Åsa's Spël ✨", result.Project!.Title);
        Assert.Equal("Räksmörgås, 日本語, 🎮", result.Project.Body);
    }

    [Fact]
    public void Unknown_extra_keys_are_ignored()
    {
        var result = ProjectParser.Parse("f.md", Doc("mystery: 1\nnested: {a: b}"));

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Thesis_type_parses()
    {
        var result = ProjectParser.Parse("f.md", Doc().Replace("type: solo", "type: thesis"));

        Assert.Equal(ProjectType.Thesis, result.Project!.Type);
    }

    // --- YAML syntax error location -----------------------------------------------

    [Fact]
    public void Syntax_error_message_names_the_line_in_the_file_not_in_the_header()
    {
        // "bad: : x" is line 3 of the file (line 2 of the header, after the opening fence).
        var result = ProjectParser.Parse("f.md", "---\ntitle: ok\nbad: : x\nz: 1\n---\nbody");

        var error = Assert.Single(result.Errors);
        Assert.Equal("f.md", error.File);
        Assert.Matches(@"line 3\b", error.Message);
    }

    [Fact]
    public void Syntax_error_line_is_file_relative_even_with_crlf_and_bom()
    {
        var result = ProjectParser.Parse("f.md", "\uFEFF---\r\ntitle: ok\r\nbad: : x\r\n---\r\n");

        var error = Assert.Single(result.Errors);
        Assert.Matches(@"line 3\b", error.Message);
    }

    [Fact]
    public void Duplicate_keys_are_reported_not_thrown()
    {
        var result = ProjectParser.Parse("f.md", Doc("title: Again"));

        Assert.Null(result.Project);
        Assert.NotEmpty(result.Errors);
        Assert.All(result.Errors, e => Assert.Equal("f.md", e.File));
    }

    // --- scalar and enum typing -----------------------------------------------------

    [Theory]
    [InlineData("type: 1")]
    [InlineData("type: 0")]
    [InlineData("type: \"2\"")]
    public void Numeric_enum_values_are_unknown_types(string line)
    {
        var result = ProjectParser.Parse("f.md", Doc().Replace("type: solo", line));

        Assert.Null(result.Project);
        Assert.Equal("type", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("kind: 0")]
    [InlineData("kind: 3")]
    public void Numeric_link_kind_is_an_unknown_kind(string kind)
    {
        var result = ProjectParser.Parse("f.md", Doc($"links:\n  - {{label: a, url: \"https://a.b\", {kind}}}"));

        Assert.Equal("links[0].kind", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Unknown_enum_error_lists_the_allowed_values()
    {
        var result = ProjectParser.Parse("f.md", Doc().Replace("type: solo", "type: weird"));

        var message = Assert.Single(result.Errors).Message;
        Assert.Contains("team", message);
        Assert.Contains("thesis", message);
    }

    [Theory]
    [InlineData("title: [a, b]", "title")]
    [InlineData("title: {a: b}", "title")]
    [InlineData("slug: [x]", "slug")]
    [InlineData("cover: {a: b}", "cover")]
    public void Collection_where_text_is_expected_is_reported(string replacementLine, string field)
    {
        var key = replacementLine[..replacementLine.IndexOf(':')];
        var lines = Doc().Split('\n').Select(l => l.StartsWith(key + ":", StringComparison.Ordinal) ? replacementLine : l);
        var result = ProjectParser.Parse("f.md", string.Join('\n', lines));

        Assert.Null(result.Project);
        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("title:")]
    [InlineData("title: \"\"")]
    [InlineData("title: \"   \"")]
    public void Empty_or_blank_required_text_names_the_field(string line)
    {
        var lines = Doc().Split('\n').Select(l => l.StartsWith("title:", StringComparison.Ordinal) ? line : l);
        var result = ProjectParser.Parse("f.md", string.Join('\n', lines));

        Assert.Null(result.Project);
        Assert.Equal("title", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("year: 99999999999")]
    [InlineData("year: 2025.0")]
    [InlineData("year: 0x7E9")]
    [InlineData("year:")]
    [InlineData("year: [2025]")]
    public void Bad_year_is_reported_against_year(string line)
    {
        var result = ProjectParser.Parse("f.md", Doc(line));

        Assert.Null(result.Project);
        Assert.Equal("year", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("featured: yes")]
    [InlineData("featured: 1")]
    [InlineData("featured:")]
    [InlineData("featured: [true]")]
    public void Bad_featured_is_reported_against_featured(string line)
    {
        var result = ProjectParser.Parse("f.md", Doc(line));

        Assert.Null(result.Project);
        Assert.Equal("featured", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Negative_order_is_accepted()
    {
        var result = ProjectParser.Parse("f.md", Doc("order: -1"));

        Assert.Equal(-1, result.Project!.Order);
    }

    [Fact]
    public void Numeric_looking_text_fields_stay_text()
    {
        var text = Doc().Replace("team: solo", "team: 4").Replace("engine: Godot", "engine: 007");
        var result = ProjectParser.Parse("f.md", text);

        Assert.Empty(result.Errors);
        Assert.Equal("4", result.Project!.Team);
        Assert.Equal("007", result.Project.Engine);
    }

    // --- lists and nested paths ------------------------------------------------------

    [Theory]
    [InlineData("roles: []")]
    [InlineData("roles: programmer")]
    [InlineData("roles: [[a, b]]")]
    [InlineData("roles: [{a: b}]")]
    public void Bad_roles_is_reported_against_roles(string line)
    {
        var lines = Doc().Split('\n').Select(l => l.StartsWith("roles:", StringComparison.Ordinal) ? line : l);
        var result = ProjectParser.Parse("f.md", string.Join('\n', lines));

        Assert.Null(result.Project);
        Assert.Equal("roles", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("tags: [{a: b}]", "tags")]
    [InlineData("highlights: one", "highlights")]
    [InlineData("highlights: [[x]]", "highlights")]
    public void Bad_optional_lists_are_reported(string line, string field)
    {
        var result = ProjectParser.Parse("f.md", Doc(line));

        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Media_missing_fields_are_pathed_by_index_and_field()
    {
        var header = "media:\n  - {kind: image, src: a.png, alt: A}\n  - {kind: image, alt: B}\n  - {kind: gif, src: c.gif}";
        var result = ProjectParser.Parse("f.md", Doc(header));

        Assert.Equal(["media[1].src", "media[2].alt"], result.Errors.Select(e => e.Field));
    }

    [Fact]
    public void Link_errors_in_later_items_use_their_own_index()
    {
        var header = "links:\n  - {label: a, url: \"https://a.b\", kind: itch}\n  - {label: b, url: \"https://a.b\", kind: steam}\n  - {url: \"https://a.b\", kind: other}";
        var result = ProjectParser.Parse("f.md", Doc(header));

        Assert.Equal("links[2].label", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData("links: itch", "links")]
    [InlineData("media: {a: b}", "media")]
    [InlineData("links: [foo]", "links[0]")]
    [InlineData("media: [[a]]", "media[0]")]
    public void Wrong_container_shape_for_links_and_media_is_reported(string line, string field)
    {
        var result = ProjectParser.Parse("f.md", Doc(line));

        Assert.Null(result.Project);
        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Blank_nested_value_is_reported_with_the_full_path()
    {
        var result = ProjectParser.Parse("f.md", Doc("links:\n  - {label: \"\", url: \"https://a.b\", kind: itch}"));

        Assert.Equal("links[0].label", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Empty_link_and_media_lists_are_fine()
    {
        var result = ProjectParser.Parse("f.md", Doc("links: []\nmedia: []"));

        Assert.Empty(result.Errors);
        Assert.Empty(result.Project!.Links);
        Assert.Empty(result.Project.Media);
    }

    // --- drafts -----------------------------------------------------------------------

    [Theory]
    [InlineData("draft: True")]
    [InlineData("draft: TRUE")]
    [InlineData("draft: \"true\"")]
    public void Draft_flag_spellings_all_mean_draft(string line)
    {
        var result = ProjectParser.Parse("f.md", $"---\ntitle: TBD\n{line}\n---\n");

        Assert.True(result.IsDraft);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Draft_false_with_missing_fields_is_still_validated()
    {
        var result = ProjectParser.Parse("f.md", "---\ntitle: X\ndraft: false\n---\n");

        Assert.False(result.IsDraft);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Draft_flag_with_the_wrong_type_is_an_error_and_not_a_silent_draft()
    {
        var result = ProjectParser.Parse("f.md", "---\ntitle: X\ndraft: maybe\n---\n");

        Assert.Contains(result.Errors, e => e.Field == "draft");
    }

    [Fact]
    public void Draft_with_a_syntax_error_is_still_reported()
    {
        var result = ProjectParser.Parse("f.md", "---\ndraft: true\ntitle: [oops\n---\n");

        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void A_complete_draft_is_flagged_and_yields_no_project()
    {
        var result = ProjectParser.Parse("f.md", Doc("draft: true"));

        Assert.True(result.IsDraft);
        Assert.Null(result.Project);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Several_problems_in_one_file_are_all_reported_with_distinct_fields()
    {
        var text = Doc("year: x\nfeatured: maybe\nlinks:\n  - {label: a, kind: nope}\nmedia: [{kind: image}]")
            .Replace("type: solo", "type: weird");

        var fields = ProjectParser.Parse("f.md", text).Errors.Select(e => e.Field).ToList();

        Assert.Contains("type", fields);
        Assert.Contains("year", fields);
        Assert.Contains("featured", fields);
        Assert.Contains("links[0].url", fields);
        Assert.Contains("links[0].kind", fields);
        Assert.Contains("media[0].src", fields);
        Assert.Contains("media[0].alt", fields);
        Assert.Equal(fields.Count, fields.Distinct().Count());
    }

    // --- CV --------------------------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("# only a comment\n")]
    [InlineData("- a\n- b\n")]
    [InlineData("just text")]
    public void Cv_that_is_not_a_mapping_is_reported_against_the_file(string yaml)
    {
        var result = CvParser.Parse("cv.yml", yaml);

        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal("cv.yml", error.File);
    }

    [Theory]
    [InlineData("experience: foo", "experience")]
    [InlineData("experience: [foo]", "experience[0]")]
    [InlineData("education: {a: b}", "education")]
    [InlineData("skills: [x]", "skills[0]")]
    [InlineData("languages: x", "languages")]
    public void Cv_wrong_container_shape_is_reported(string yaml, string field)
    {
        var result = CvParser.Parse("cv.yml", yaml);

        Assert.Null(result.Value);
        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Cv_skill_group_and_language_fields_are_required_and_pathed()
    {
        var yaml = "skills:\n  - {items: [C#]}\n  - {group: G, items: [x]}\nlanguages:\n  - {name: English}\n  - {level: B2}";
        var fields = CvParser.Parse("cv.yml", yaml).Errors.Select(e => e.Field).ToList();

        Assert.Equal(["skills[0].group", "languages[0].level", "languages[1].name"], fields);
    }

    [Fact]
    public void Cv_entry_points_and_tags_must_be_text_lists()
    {
        var yaml = "experience:\n  - {title: T, organisation: O, place: P, start: 2020, end: 2021, points: one, tags: [{a: b}]}";
        var fields = CvParser.Parse("cv.yml", yaml).Errors.Select(e => e.Field).ToList();

        Assert.Equal(["experience[0].points", "experience[0].tags"], fields);
    }

    [Fact]
    public void Cv_errors_across_sections_are_all_collected()
    {
        var yaml = "experience:\n  - {organisation: O, place: P, start: 2020, end: 2021}\neducation:\n  - {title: T, organisation: O, place: P, start: 2020}";
        var fields = CvParser.Parse("cv.yml", yaml).Errors.Select(e => e.Field).ToList();

        Assert.Equal(["experience[0].title", "education[0].end"], fields);
    }

    [Theory]
    [InlineData("start: 2019", "2019")]
    [InlineData("start: 2019-03", "2019-03")]
    [InlineData("start: \"2019-03\"", "2019-03")]
    [InlineData("start: Present", "Present")]
    [InlineData("start: Mar 2019", "Mar 2019")]
    public void Cv_dates_are_never_reinterpreted(string startLine, string expected)
    {
        var yaml = $"experience:\n  - {{title: T, organisation: O, place: P, {startLine}, end: 2021}}";
        var result = CvParser.Parse("cv.yml", yaml);

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Value!.Experience[0].Start);
    }

    [Fact]
    public void Cv_date_range_in_wrong_order_is_not_this_parsers_concern_and_keeps_file_order()
    {
        var yaml = "experience:\n  - {title: Old, organisation: O, place: P, start: 2010, end: 2011}\n  - {title: New, organisation: O, place: P, start: 2024, end: Present}\n  - {title: Mid, organisation: O, place: P, start: 2015, end: 2016}";
        var result = CvParser.Parse("cv.yml", yaml);

        Assert.Equal(["Old", "New", "Mid"], result.Value!.Experience.Select(e => e.Title));
    }

    [Fact]
    public void Cv_handles_unicode_and_crlf()
    {
        var yaml = "experience:\r\n  - {title: Utvecklare, organisation: Åre Spelstudio, place: Göteborg, start: 2020, end: 2021, note: \"日本語\"}\r\n";
        var result = CvParser.Parse("cv.yml", yaml);

        Assert.Empty(result.Errors);
        Assert.Equal("Åre Spelstudio", result.Value!.Experience[0].Organisation);
        Assert.Equal("日本語", result.Value.Experience[0].Note);
    }

    [Fact]
    public void Cv_syntax_error_message_names_the_line()
    {
        var result = CvParser.Parse("cv.yml", "experience: []\neducation: [unclosed");

        var error = Assert.Single(result.Errors);
        Assert.Matches(@"line [23]\b", error.Message);
    }

    // --- Site ------------------------------------------------------------------------

    private const string SiteYaml = "name: N\ntagline: T\nintro: I\n";

    [Fact]
    public void Site_nav_and_social_are_optional()
    {
        var result = SiteParser.Parse("site.yml", SiteYaml);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Value!.Nav);
        Assert.Empty(result.Value.Social);
    }

    [Theory]
    [InlineData("")]
    [InlineData("- a\n")]
    [InlineData("plain")]
    public void Site_that_is_not_a_mapping_is_reported(string yaml)
    {
        var result = SiteParser.Parse("site.yml", yaml);

        Assert.Null(result.Value);
        Assert.Equal("site.yml", Assert.Single(result.Errors).File);
    }

    [Fact]
    public void Site_all_missing_required_fields_are_reported_together()
    {
        var result = SiteParser.Parse("site.yml", "nav: []\n");

        Assert.Null(result.Value);
        Assert.Equal(["name", "tagline", "intro"], result.Errors.Select(e => e.Field));
    }

    [Fact]
    public void Site_blank_name_is_reported()
    {
        var result = SiteParser.Parse("site.yml", "name: \"\"\ntagline: T\nintro: I\n");

        Assert.Equal("name", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Site_social_and_nav_errors_are_pathed()
    {
        var yaml = SiteYaml + "nav:\n  - {label: A}\n  - {path: /b}\nsocial:\n  - {label: x, kind: itch}\n";
        var fields = SiteParser.Parse("site.yml", yaml).Errors.Select(e => e.Field).ToList();

        Assert.Equal(["nav[0].path", "nav[1].label", "social[0].url"], fields);
    }

    [Fact]
    public void Site_nav_wrong_shape_is_reported()
    {
        var result = SiteParser.Parse("site.yml", SiteYaml + "nav: Home\n");

        Assert.Equal("nav", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public void Site_errors_in_nav_are_returned_even_when_name_is_fine_and_value_is_withheld()
    {
        var result = SiteParser.Parse("site.yml", SiteYaml + "nav:\n  - {label: A}\n");

        Assert.Null(result.Value);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Site_unicode_and_crlf()
    {
        var result = SiteParser.Parse("site.yml", "name: Åsa Öberg\r\ntagline: \"Spel ✨\"\r\nintro: Hej\r\n");

        Assert.Empty(result.Errors);
        Assert.Equal("Åsa Öberg", result.Value!.Name);
    }
}
