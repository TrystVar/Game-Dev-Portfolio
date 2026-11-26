using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #34: the rendered /cv page on a controlled content set (order, strip, download button) and on the real content (no contact details).</summary>
public sealed partial class CvPageIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-cvpage-" + Guid.NewGuid().ToString("N"));

    public CvPageIntegrationTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        Directory.CreateDirectory(Path.Combine(_root, "files"));
        File.WriteAllBytes(Path.Combine(_root, "files", "cv.pdf"), new byte[2048]);
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(
            Path.Combine(_root, "cv.yml"),
            """
            experience:
              - { title: ExpNewest, organisation: O, place: P, start: March 2024, end: Present }
              - { title: ExpOldest, organisation: O, place: P, start: May 2019, end: June 2020 }
            education:
              - { title: EduNewest, organisation: O, place: P, start: 2022, end: 2024 }
              - { title: EduOldest, organisation: O, place: P, start: 2015, end: 2018 }
            skills:
              - { group: GroupAlpha, items: [ItemOne, ItemTwo] }
              - { group: GroupBeta, items: [ItemThree] }
            languages:
              - { name: LangOne, level: LevelOne }
              - { name: LangTwo, level: LevelTwo }
            """);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static async Task<string> BodyAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private HttpClient ControlledClient() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root)).CreateClient();

    [Fact]
    public async Task Cv_renders_entries_in_file_order_newest_first_in_each_section()
    {
        using var client = ControlledClient();

        var html = await BodyAsync(client, "/cv");

        Assert.True(html.IndexOf("ExpNewest", StringComparison.Ordinal) < html.IndexOf("ExpOldest", StringComparison.Ordinal));
        Assert.True(html.IndexOf("EduNewest", StringComparison.Ordinal) < html.IndexOf("EduOldest", StringComparison.Ordinal));
        Assert.True(html.IndexOf("ExpOldest", StringComparison.Ordinal) < html.IndexOf("EduNewest", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cv_renders_the_skills_and_languages_strip_with_groups_items_and_levels()
    {
        using var client = ControlledClient();

        var html = await BodyAsync(client, "/cv");
        var strip = TestSite.Between(html, "Skills and languages", "</main>");

        foreach (var text in new[] { "GroupAlpha", "ItemOne", "ItemTwo", "GroupBeta", "ItemThree", "LangOne", "LevelOne", "LangTwo", "LevelTwo" })
        {
            Assert.Contains(text, strip);
        }
    }

    [Fact]
    public async Task Download_button_is_a_real_keyboard_reachable_anchor_to_the_pdf()
    {
        using var client = ControlledClient();

        var html = await BodyAsync(client, "/cv");

        var link = TestSite.Anchor().Matches(html).Single(m => TestSite.Attr(m.Groups[1].Value, "href") == "/files/cv.pdf");
        Assert.DoesNotContain("tabindex", link.Groups[1].Value);
        Assert.DoesNotContain("disabled", link.Groups[1].Value);
        Assert.DoesNotContain("aria-hidden=\"true\"", link.Groups[1].Value);
    }

    [Fact]
    public async Task Real_cv_page_renders_and_shows_no_email_or_phone()
    {
        using var client = new WebApplicationFactory<Program>().CreateClient();

        var html = await BodyAsync(client, "/cv");

        Assert.DoesNotContain("mailto:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tel:", html, StringComparison.OrdinalIgnoreCase);
        var main = TestSite.Between(html, "<main", "</main>");
        var text = Tags().Replace(main, " ");
        Assert.DoesNotContain('@', text);
        Assert.DoesNotMatch(@"\+?\d[\d\s().-]{7,}\d", text);
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();
}
