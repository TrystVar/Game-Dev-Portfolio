using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>
/// Issue #26 against a controlled content set: cards and capsules, every type (including a thesis),
/// an unknown role, and a draft whose roles must not create chips.
/// </summary>
public sealed class FilterFixture : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-filter-" + Guid.NewGuid().ToString("N"));

    public FilterFixture()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");

        Add("card-prog-team", "full", "team", "Programmer");
        Add("card-audio-solo", "full", "solo", "Composer", "3D artist");
        Add("card-thesis", "full", "thesis", "Game designer");
        Add("card-wizard", "full", "solo", "Wizard");
        Add("mini-audio-team", "mini", "team", "Sound designer");
        Add("mini-prog-mod", "mini", "mod", "Developer");
        Add("hidden-draft", "full", "solo", "Project manager", draft: true);

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
    }

    public WebApplicationFactory<Program> Factory { get; }

    public void Dispose()
    {
        Factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private void Add(string slug, string size, string type, string role, string? role2 = null, bool draft = false)
    {
        var dir = Path.Combine(_root, "projects", slug);
        Directory.CreateDirectory(dir);
        var roles = role2 is null ? $"[{role}]" : $"[{role}, {role2}]";
        var cover = size == "full" ? "cover: cover.png\ncoverAlt: a\n" : "";
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: {roles}\nteam: solo\nengine: e\ncontext: c\ntype: {type}\nsize: {size}\n{cover}draft: {(draft ? "true" : "false")}\n---\nBody\n");
        if (size == "full")
        {
            File.WriteAllBytes(Path.Combine(dir, "cover.png"), [0x89, 0x50, 0x4E, 0x47, 1]);
        }
    }
}

public class HomeFilteringFixtureTests(FilterFixture fixture) : IClassFixture<FilterFixture>
{
    private async Task<string> MainAsync(string path)
    {
        var response = await fixture.Factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>");
    }

    private static string[] Slugs(string main) =>
        Regex.Matches(main, @"href=""/projects/([^""]+)""").Select(m => m.Groups[1].Value).ToArray();

    private static string[] CardSlugs(string main) => main.Contains("project-grid") ? Slugs(TestSite.Between(main, "project-grid", main.Contains("project-capsules") ? "project-capsules" : "</main")) : [];

    private static string[] CapsuleSlugs(string main) => main.Contains("project-capsules") ? Slugs(main[main.IndexOf("project-capsules", StringComparison.Ordinal)..]) : [];

    private static List<(string Text, string Href, bool Current)> Links(string main) =>
        TestSite.Anchor().Matches(main).Select(m => (m.Groups[2].Value.Trim(), TestSite.Attr(m.Groups[1].Value, "href"), m.Groups[1].Value.Contains("aria-current=\"true\""))).ToList();

    [Fact]
    public async Task Unfiltered_page_shows_every_visible_project_and_the_thesis_chip_but_no_draft_chip()
    {
        var main = await MainAsync("/");

        Assert.Equal(6, Slugs(main).Length);
        Assert.DoesNotContain("hidden-draft", main);
        var links = Links(main);
        Assert.Contains(links, l => l.Text == "Thesis" && l.Href == "/?type=thesis");
        Assert.Contains(links, l => l.Text == "Mod");
        // The only Management role belongs to a draft, so there is no Management chip.
        Assert.DoesNotContain(links, l => l.Text == "Management");
        Assert.DoesNotContain("Clear filters", main);
        Assert.DoesNotContain("aria-current", main);
        Assert.DoesNotContain("No projects match", main);
    }

    [Fact]
    public async Task Type_chips_follow_the_fixed_order_solo_team_mod_thesis()
    {
        var main = await MainAsync("/");
        var types = TestSite.Between(main, "Type</p>", "</ul>");

        var labels = Links(types).Select(l => l.Text).ToList();
        Assert.Equal(["Solo", "Team", "Mod", "Thesis"], labels);
    }

    [Fact]
    public async Task Thesis_filter_shows_only_the_thesis_and_marks_its_chip_current()
    {
        var main = await MainAsync("/?type=thesis");

        Assert.Equal(["card-thesis"], Slugs(main));
        Assert.DoesNotContain("No projects match", main);
        Assert.Contains(Links(main), l => l.Text == "Thesis" && l.Current && l.Href == "/");
    }

    [Fact]
    public async Task Role_filter_includes_matching_cards_and_capsules_in_their_own_sections()
    {
        var main = await MainAsync("/?role=audio");

        Assert.Equal(["card-audio-solo"], CardSlugs(main));
        Assert.Equal(["mini-audio-team"], CapsuleSlugs(main));
        Assert.Contains("Mini projects", main);
    }

    [Fact]
    public async Task A_project_with_several_roles_matches_any_of_their_groups()
    {
        // card-audio-solo has Composer (Audio) and 3D artist (Art).
        Assert.Contains("card-audio-solo", Slugs(await MainAsync("/?role=art")));
        Assert.Contains("card-audio-solo", Slugs(await MainAsync("/?role=audio")));
    }

    [Fact]
    public async Task Role_and_type_are_an_and_across_cards_and_capsules()
    {
        var main = await MainAsync("/?role=programming&type=mod");

        Assert.Empty(CardSlugs(main));
        Assert.Equal(["mini-prog-mod"], CapsuleSlugs(main));
        Assert.DoesNotContain("project-grid", main);
    }

    [Fact]
    public async Task Capsule_section_is_omitted_when_only_cards_match()
    {
        var main = await MainAsync("/?role=design");

        Assert.Equal(["card-thesis"], Slugs(main));
        Assert.DoesNotContain("project-capsules", main);
        Assert.DoesNotContain("Mini projects", main);
    }

    [Theory]
    [InlineData("/?role=%20AuDio%20")]
    [InlineData("/?role=AUDIO")]
    [InlineData("/?role=%09audio")]
    public async Task Query_values_are_trimmed_and_case_insensitive(string path)
    {
        var main = await MainAsync(path);

        Assert.Equal(["card-audio-solo", "mini-audio-team"], Slugs(main).OrderBy(s => s).ToArray());
        Assert.Contains(Links(main), l => l.Text == "Audio" && l.Current);
    }

    [Fact]
    public async Task Filtering_keeps_the_unfiltered_relative_order()
    {
        var all = Slugs(await MainAsync("/"));
        var solo = Slugs(await MainAsync("/?type=solo"));

        Assert.True(solo.Length > 1);
        Assert.Equal(all.Where(solo.Contains).ToArray(), solo);
    }

    [Fact]
    public async Task A_valid_filter_with_no_match_shows_the_empty_state_and_keeps_the_chips()
    {
        var main = await MainAsync("/?role=management");

        Assert.Empty(Slugs(main));
        Assert.Contains("No projects match these filters.", main);
        Assert.DoesNotContain("project-grid", main);
        Assert.DoesNotContain("project-capsules", main);
        Assert.Contains(Links(main), l => l.Text == "Design");
        Assert.Equal(2, Links(main).Count(l => l.Text == "Clear filters" && l.Href == "/"));
    }

    [Fact]
    public async Task Active_chip_links_drop_only_their_own_group_and_inactive_ones_keep_the_other()
    {
        var links = Links(await MainAsync("/?role=audio&type=team"));

        Assert.Equal(2, links.Count(l => l.Current));
        Assert.Contains(links, l => l.Text == "Audio" && l.Current && l.Href == "/?type=team");
        Assert.Contains(links, l => l.Text == "Team" && l.Current && l.Href == "/?role=audio");
        Assert.Contains(links, l => l.Text == "Art" && !l.Current && l.Href == "/?role=art&amp;role=audio&amp;type=team");
        Assert.Contains(links, l => l.Text == "Thesis" && !l.Current && l.Href == "/?role=audio&amp;type=team&amp;type=thesis");
    }

    [Fact]
    public async Task Clear_filters_shows_only_when_a_valid_filter_is_applied()
    {
        Assert.DoesNotContain("Clear filters", await MainAsync("/?role=nonsense&type=nonsense"));
        Assert.Contains("Clear filters", await MainAsync("/?type=solo"));
        Assert.Contains("Clear filters", await MainAsync("/?role=nonsense&type=solo"));
    }

    [Fact]
    public async Task An_invalid_value_does_not_cancel_a_valid_one_in_the_other_group()
    {
        var main = await MainAsync("/?role=nonsense&type=thesis");

        Assert.Equal(["card-thesis"], Slugs(main));
    }

    [Fact]
    public async Task Unknown_role_projects_show_unfiltered_but_never_under_a_role_filter()
    {
        Assert.Contains("card-wizard", Slugs(await MainAsync("/")));
        foreach (var role in new[] { "design", "programming", "art", "audio", "management" })
        {
            Assert.DoesNotContain("card-wizard", Slugs(await MainAsync("/?role=" + role)));
        }

        Assert.Contains("card-wizard", Slugs(await MainAsync("/?type=solo")));
    }

    [Fact]
    public async Task A_draft_is_never_shown_under_a_filter_that_matches_its_roles()
    {
        var main = await MainAsync("/?role=management");

        Assert.DoesNotContain("hidden-draft", main);
    }

    [Fact]
    public async Task Repeated_roles_show_the_union_across_cards_and_capsules()
    {
        var main = await MainAsync("/?role=audio&role=programming");

        Assert.Equal(["card-audio-solo", "card-prog-team"], CardSlugs(main).OrderBy(s => s).ToArray());
        Assert.Equal(["mini-audio-team", "mini-prog-mod"], CapsuleSlugs(main).OrderBy(s => s).ToArray());
    }

    [Fact]
    public async Task Audio_and_team_or_solo_is_audio_and_either_type()
    {
        var main = await MainAsync("/?role=audio&type=team&type=solo");

        Assert.Equal(["card-audio-solo"], CardSlugs(main));
        Assert.Equal(["mini-audio-team"], CapsuleSlugs(main));
        var links = Links(main);
        Assert.Equal(3, links.Count(l => l.Current));
        Assert.Contains(links, l => l.Text == "Team" && l.Current && l.Href == "/?role=audio&amp;type=solo");
        Assert.Contains(links, l => l.Text == "Solo" && l.Current && l.Href == "/?role=audio&amp;type=team");
        Assert.Contains(links, l => l.Text == "Mod" && !l.Current && l.Href == "/?role=audio&amp;type=solo&amp;type=team&amp;type=mod");
    }

    [Fact]
    public async Task Invalid_repeated_values_are_ignored_individually_and_all_invalid_means_no_filter()
    {
        Assert.Equal(["card-thesis"], Slugs(await MainAsync("/?type=nonsense&type=thesis&type=")));

        var main = await MainAsync("/?role=a&role=b&type=c");
        Assert.Equal(6, Slugs(main).Length);
        Assert.DoesNotContain("Clear filters", main);
        Assert.DoesNotContain("aria-current", main);
    }

    [Theory]
    [InlineData("/?role=<script>alert(1)</script>")]
    [InlineData("/?type=\"><img src=x onerror=alert(1)>")]
    [InlineData("/?role=%27%20onmouseover%3D%27x&type=%22%3E%3Csvg%2Fonload%3Dx%3E")]
    public async Task Hostile_query_values_are_not_echoed_into_the_page(string path)
    {
        var response = await fixture.Factory.CreateClient().GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("alert(1)", html);
        Assert.DoesNotContain("onerror", html);
        Assert.DoesNotContain("onmouseover", html);
        Assert.DoesNotContain("<svg", html);
    }

    [Fact]
    public async Task Three_roles_show_the_union_and_each_chip_removes_only_its_own_value()
    {
        var main = await MainAsync("/?role=design&role=audio&role=programming");

        Assert.Equal(["card-audio-solo", "card-prog-team", "card-thesis"], CardSlugs(main).OrderBy(s => s).ToArray());
        Assert.Equal(["mini-audio-team", "mini-prog-mod"], CapsuleSlugs(main).OrderBy(s => s).ToArray());
        var links = Links(main);
        Assert.Equal(3, links.Count(l => l.Current));
        Assert.Contains(links, l => l.Text == "Programming" && l.Current && l.Href == "/?role=design&amp;role=audio");
        Assert.Contains(links, l => l.Text == "Art" && !l.Current && l.Href == "/?role=design&amp;role=programming&amp;role=art&amp;role=audio");
    }

    [Fact]
    public async Task Thesis_or_another_type_shows_both_and_both_chips_are_current()
    {
        var main = await MainAsync("/?type=thesis&type=mod");

        Assert.Equal(["card-thesis"], CardSlugs(main));
        Assert.Equal(["mini-prog-mod"], CapsuleSlugs(main));
        var links = Links(main);
        Assert.Contains(links, l => l.Text == "Thesis" && l.Current && l.Href == "/?type=mod");
        Assert.Contains(links, l => l.Text == "Mod" && l.Current && l.Href == "/?type=thesis");
        Assert.Contains(links, l => l.Text == "Solo" && !l.Current && l.Href == "/?type=solo&amp;type=mod&amp;type=thesis");
    }

    [Fact]
    public async Task Empty_state_with_several_filters_keeps_every_chip_current_and_offers_two_clear_links()
    {
        // Audio and Art projects are solo or team; the only thesis is a Design project.
        var main = await MainAsync("/?role=audio&role=art&type=thesis");

        Assert.Empty(Slugs(main));
        Assert.Contains("No projects match these filters.", main);
        Assert.DoesNotContain("project-grid", main);
        Assert.DoesNotContain("project-capsules", main);
        var links = Links(main);
        Assert.Equal(3, links.Count(l => l.Current));
        Assert.Contains(links, l => l.Text == "Thesis" && l.Current && l.Href == "/?role=art&amp;role=audio");
        Assert.Contains(links, l => l.Text == "Audio" && l.Current && l.Href == "/?role=art&amp;type=thesis");
        Assert.Equal(2, links.Count(l => l.Text == "Clear filters" && l.Href == "/"));
    }

    [Fact]
    public async Task Blank_values_before_valid_ones_in_both_groups_are_dropped()
    {
        var main = await MainAsync("/?role=&role=audio&type=&type=team");

        Assert.Equal(["mini-audio-team"], Slugs(main));
        Assert.Contains(Links(main), l => l.Text == "Audio" && l.Current && l.Href == "/?type=team");
    }

    [Fact]
    public async Task Chip_links_ignore_repeat_order_case_whitespace_and_duplicates()
    {
        var canonical = Links(await MainAsync("/?role=art&role=audio&type=solo&type=team"));
        var shuffled = Links(await MainAsync("/?type=team&role=AUDIO&type=solo&role=%20art%20&role=audio&type=TEAM"));

        Assert.Equal(canonical, shuffled);
        Assert.Equal(4, shuffled.Count(l => l.Current));
        Assert.Contains(shuffled, l => l.Text == "Design" && l.Href == "/?role=design&amp;role=art&amp;role=audio&amp;type=solo&amp;type=team");
    }

    [Fact]
    public async Task Hostile_repeated_values_are_not_echoed_and_valid_ones_still_filter()
    {
        var response = await fixture.Factory.CreateClient().GetAsync(
            "/?role=audio&role=%3Cscript%3Ezzhostile%3C%2Fscript%3E&role=%22%20onfocus%3Dzzhostile&type=team&type=%3Cimg%20src%3Dx%20onerror%3Dzzhostile%3E");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("zzhostile", html);
        Assert.Equal(["mini-audio-team"], Slugs(TestSite.Between(html, "<main", "</main>")));
    }
}
