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
        return TestSite.WithoutHidden(TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>"));
    }

    private static string[] Slugs(string main) =>
        Regex.Matches(main, @"href=""/projects/([^""]+)""").Select(m => m.Groups[1].Value).ToArray();

    private string[] Expected(Func<Portfolio.Web.Content.Models.Project, bool> predicate) =>
        factory.Services.GetRequiredService<IContentStore>().Projects.Where(p => p.Url is null).Where(predicate).OrderBy(p => p.Size == Portfolio.Web.Content.Models.ProjectSize.Mini).Select(p => p.Slug).ToArray();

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

    [Fact]
    public async Task Every_project_is_rendered_with_filter_data_and_only_non_matching_ones_are_hidden()
    {
        var response = await factory.CreateClient().GetAsync("/?type=solo");
        var html = await response.Content.ReadAsStringAsync();
        var projects = factory.Services.GetRequiredService<IContentStore>().Projects;

        var articles = Regex.Matches(html, @"<article class=""project-(?:card|capsule)""([^>]*)>");
        Assert.Equal(projects.Count, articles.Count);
        foreach (Match a in articles)
        {
            var attrs = a.Groups[1].Value;
            var type = TestSite.Attr(attrs, "data-type");
            Assert.NotEmpty(type);
            Assert.Equal(type != "solo", attrs.Contains(" hidden", StringComparison.Ordinal));
            Assert.Contains("data-roles=", attrs);
        }
    }

    private async Task<string> RawAsync(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Project_view_carries_the_active_roles_and_types_even_when_no_project_matches()
    {
        var html = await RawAsync("/?role=audio&role=art&type=thesis");

        var attrs = Regex.Match(html, @"<div id=""project-view""([^>]*)>").Groups[1].Value;
        Assert.Equal(["art", "audio"], TestSite.Attr(attrs, "data-roles").Split(' ').Order());
        Assert.Equal("thesis", TestSite.Attr(attrs, "data-types"));

        var none = Regex.Match(await RawAsync("/"), @"<div id=""project-view""([^>]*)>").Groups[1].Value;
        Assert.Equal("", TestSite.Attr(none, "data-roles"));
        Assert.Equal("", TestSite.Attr(none, "data-types"));
    }

    [Fact]
    public async Task Chips_carry_their_group_and_lowercase_value()
    {
        var html = await RawAsync("/");

        var chips = TestSite.Anchor().Matches(html)
            .Select(m => m.Groups[1].Value)
            .Where(a => a.Contains("filter-chip", StringComparison.Ordinal))
            .Select(a => (Group: TestSite.Attr(a, "data-group"), Value: TestSite.Attr(a, "data-value"))).ToList();

        Assert.Contains(("role", "audio"), chips);
        Assert.Contains(("type", "team"), chips);
        Assert.All(chips, c => Assert.True(c.Group is "role" or "type"));
        Assert.All(chips, c => Assert.Equal(c.Value.ToLowerInvariant(), c.Value));
    }

    [Fact]
    public async Task No_match_hides_the_wrappers_and_every_item_but_keeps_the_empty_message()
    {
        var html = await RawAsync("/?role=audio&type=thesis");

        Assert.Contains("class=\"filter-empty\"", html);
        Assert.Matches(@"<div class=""project-grid""[^>]* hidden", html);
        Assert.Matches(@"<section class=""project-capsules""[^>]* hidden", html);
        var articles = Regex.Matches(html, @"<article class=""project-(?:card|capsule)""([^>]*)>");
        Assert.NotEmpty(articles);
        Assert.All(articles, a => Assert.Contains(" hidden", a.Groups[1].Value));
    }

    [Fact]
    public async Task A_matching_query_leaves_the_wrappers_visible()
    {
        var html = await RawAsync("/?type=solo");

        Assert.DoesNotMatch(@"<div class=""project-grid""[^>]* hidden", html);
        Assert.DoesNotMatch(@"<section class=""project-capsules""[^>]* hidden", html);
    }

    [Fact]
    public async Task A_multi_role_project_matches_each_of_its_role_queries_and_lists_all_its_roles()
    {
        var multi = factory.Services.GetRequiredService<IContentStore>().Projects
            .First(p => p.Roles.Select(RoleGroups.FromRole).Distinct().Count() > 1);
        var groups = multi.Roles.Select(RoleGroups.FromRole).OfType<RoleGroup>().Distinct().Select(RoleGroups.QueryValue).ToList();

        foreach (var g in groups)
        {
            Assert.Contains(multi.Slug, Slugs(await MainAsync("/?role=" + g)));
        }

        var html = await RawAsync("/");
        var article = Regex.Matches(html, @"<article class=""project-(?:card|capsule)""([^>]*)>.*?</article>", RegexOptions.Singleline)
            .First(m => m.Value.Contains($"href=\"/projects/{multi.Slug}\""));
        Assert.Equal(groups.Order(), TestSite.Attr(article.Groups[1].Value, "data-roles").Split(' ').Order());
    }
}
