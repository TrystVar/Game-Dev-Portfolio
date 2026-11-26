using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Repository;
using Portfolio.Web.Filtering;

namespace Portfolio.Tests;

/// <summary>Issue #26 on the rendered home page: query-string filters apply to cards and capsules, chips are links.</summary>
public class HomeFilteringTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<string> MainAsync(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>");
    }

    private static string[] Slugs(string main) =>
        Regex.Matches(main, @"href=""/projects/([^""]+)""").Select(m => m.Groups[1].Value).ToArray();

    private string[] Expected(Func<Portfolio.Web.Content.Models.Project, bool> predicate) =>
        factory.Services.GetRequiredService<IContentStore>().Projects.Where(predicate).OrderBy(p => p.Size == Portfolio.Web.Content.Models.ProjectSize.Mini).Select(p => p.Slug).ToArray();

    [Fact]
    public async Task No_query_renders_every_visible_project_and_no_clear_link()
    {
        var main = await MainAsync("/");

        Assert.Equal(Expected(_ => true), Slugs(main));
        Assert.DoesNotContain("Clear filters", main);
        Assert.DoesNotContain("aria-current", main);
    }

    [Fact]
    public async Task Role_filter_applies_to_cards_and_capsules()
    {
        var main = await MainAsync("/?role=audio");

        var expected = Expected(p => p.Roles.Any(r => RoleGroups.FromRole(r) == RoleGroup.Audio));
        Assert.Equal(expected, Slugs(main));
        Assert.NotEmpty(expected);
        Assert.Contains("Clear filters", main);
    }

    [Fact]
    public async Task Type_filter_applies()
    {
        var main = await MainAsync("/?type=solo");

        Assert.Equal(Expected(p => p.Type == Portfolio.Web.Content.Models.ProjectType.Solo), Slugs(main));
    }

    [Fact]
    public async Task Combined_filter_is_an_and()
    {
        var main = await MainAsync("/?role=programming&type=team");

        Assert.Equal(
            Expected(p => p.Type == Portfolio.Web.Content.Models.ProjectType.Team && p.Roles.Any(r => RoleGroups.FromRole(r) == RoleGroup.Programming)),
            Slugs(main));
    }

    [Theory]
    [InlineData("/?role=foo")]
    [InlineData("/?type=bar")]
    [InlineData("/?role=&type=")]
    [InlineData("/?role=%00%3Cscript%3E")]
    public async Task Unknown_values_are_ignored_and_show_everything(string path)
    {
        var main = await MainAsync(path);

        Assert.Equal(Expected(_ => true), Slugs(main));
        Assert.DoesNotContain("aria-current", main);
        Assert.DoesNotContain("<script", main);
        Assert.DoesNotContain("No projects match", main);
    }

    [Fact]
    public async Task Repeated_values_combine_with_or_within_a_group()
    {
        var audioOrArt = Expected(p => p.Roles.Any(r => RoleGroups.FromRole(r) is RoleGroup.Audio or RoleGroup.Art));

        Assert.Equal(audioOrArt, Slugs(await MainAsync("/?role=audio&role=art")));
        Assert.Equal(audioOrArt, Slugs(await MainAsync("/?role=art&role=AUDIO&role=audio")));
        Assert.Equal(
            Expected(p => p.Type is Portfolio.Web.Content.Models.ProjectType.Team or Portfolio.Web.Content.Models.ProjectType.Solo),
            Slugs(await MainAsync("/?type=team&type=solo")));
    }

    [Fact]
    public async Task Role_and_repeated_types_are_audio_and_either_type()
    {
        var main = await MainAsync("/?role=audio&type=team&type=solo");

        Assert.Equal(
            Expected(p => p.Roles.Any(r => RoleGroups.FromRole(r) == RoleGroup.Audio)
                && p.Type is Portfolio.Web.Content.Models.ProjectType.Team or Portfolio.Web.Content.Models.ProjectType.Solo),
            Slugs(main));
    }

    [Fact]
    public async Task A_valid_value_next_to_an_invalid_one_still_filters()
    {
        Assert.Equal(Slugs(await MainAsync("/?role=audio")), Slugs(await MainAsync("/?role=foo&role=audio&role=")));
    }

    [Fact]
    public async Task Role_query_is_case_insensitive() => Assert.Equal(Slugs(await MainAsync("/?role=audio")), Slugs(await MainAsync("/?role=AUDIO")));

    [Fact]
    public async Task A_valid_filter_with_no_match_shows_an_empty_state_with_a_clear_link()
    {
        // The thesis is not an audio project, so this valid filter matches nothing.
        var main = await MainAsync("/?role=audio&type=thesis");

        Assert.Empty(Slugs(main));
        Assert.Contains("No projects match these filters.", main);
        Assert.DoesNotContain("project-grid", main);
        Assert.DoesNotContain("Mini projects", main);
        Assert.Contains("href=\"/\"", main);
    }

    [Fact]
    public async Task Mini_section_is_omitted_when_only_cards_match()
    {
        var content = factory.Services.GetRequiredService<IContentStore>();
        var minis = content.Projects.Where(p => p.Size == Portfolio.Web.Content.Models.ProjectSize.Mini).ToList();
        var roleOnlyOnFull = Enum.GetValues<RoleGroup>()
            .Cast<RoleGroup?>()
            .FirstOrDefault(g => minis.All(m => m.Roles.All(r => RoleGroups.FromRole(r) != g))
                                 && content.Projects.Any(p => p.Roles.Any(r => RoleGroups.FromRole(r) == g)));
        if (roleOnlyOnFull is null)
        {
            return;
        }

        var main = await MainAsync("/?role=" + RoleGroups.QueryValue(roleOnlyOnFull.Value));

        Assert.DoesNotContain("project-capsules", main);
        Assert.Contains("project-grid", main);
    }

    [Theory]
    [InlineData("Role")]
    [InlineData("Type")]
    public async Task Each_chip_list_is_labelled_by_its_visible_label(string label)
    {
        var main = await MainAsync("/");

        var m = Regex.Match(main, "<p class=\"filter-bar__label\" id=\"([^\"]+)\">" + label + "</p>");
        Assert.True(m.Success);
        Assert.Contains($"<ul class=\"filter-bar__chips\" aria-labelledby=\"{m.Groups[1].Value}\">", main);
    }

    [Fact]
    public async Task Chips_are_links_for_present_groups_and_the_active_one_has_aria_current()
    {
        var main = await MainAsync("/?role=audio&type=team");
        var nav = TestSite.Between(main, "<div class=\"filter-bar\"", "<div class=\"project-grid\"");

        Assert.Contains("aria-label=\"Filter projects\"", nav);
        var chips = TestSite.Anchor().Matches(nav).Select(m => (Href: TestSite.Attr(m.Groups[1].Value, "href"), Current: m.Groups[1].Value.Contains("aria-current=\"true\""), Text: m.Groups[2].Value.Trim())).ToList();

        Assert.Equal(2, chips.Count(c => c.Current));
        Assert.Contains(chips, c => c.Text == "Audio" && c.Current && c.Href == "/?type=team");
        Assert.Contains(chips, c => c.Text == "Team" && c.Current && c.Href == "/?role=audio");
        Assert.Contains(chips, c => c.Text == "Design" && !c.Current && c.Href == "/?role=design&amp;role=audio&amp;type=team");
        Assert.Contains(chips, c => c.Text == "Clear filters" && c.Href == "/");
        Assert.Contains(chips, c => c.Text == "Thesis" && !c.Current);
    }

    [Fact]
    public async Task Several_chips_in_a_group_are_current_and_toggle_independently()
    {
        var main = await MainAsync("/?role=audio&role=art");
        var nav = TestSite.Between(main, "<div class=\"filter-bar\"", "<div class=\"project-grid\"");
        var chips = TestSite.Anchor().Matches(nav).Select(m => (Href: TestSite.Attr(m.Groups[1].Value, "href"), Current: m.Groups[1].Value.Contains("aria-current=\"true\""), Text: m.Groups[2].Value.Trim())).ToList();

        Assert.Contains(chips, c => c.Text == "Audio" && c.Current && c.Href == "/?role=art");
        Assert.Contains(chips, c => c.Text == "Art" && c.Current && c.Href == "/?role=audio");
        Assert.Contains(chips, c => c.Text == "Design" && !c.Current && c.Href == "/?role=design&amp;role=art&amp;role=audio");
        Assert.Contains("Clear filters", main);
    }
}
