using Portfolio.Web.Content.Models;
using Portfolio.Web.Filtering;

namespace Portfolio.Tests;

/// <summary>Pure filtering logic (issue #26): role groups, query parsing, matching, chips.</summary>
public class ProjectFilterTests
{
    private static Project Make(string slug, ProjectType type, params string[] roles) => new()
    {
        Title = slug,
        Slug = slug,
        Tagline = "t",
        Roles = roles,
        Team = "solo",
        Engine = "e",
        Context = "c",
        Type = type,
        Body = "",
    };

    private static readonly Project[] Sample =
    [
        Make("a", ProjectType.Team, "Game designer", "Programmer"),
        Make("b", ProjectType.Solo, "Sound designer"),
        Make("c", ProjectType.Team, "composer", "3D artist"),
        Make("d", ProjectType.Mod, "Programmer", "Wizard"),
    ];

    private static FilterQuery Q(string? role, string? type) => FilterQuery.Parse(role is null ? [] : [role], type is null ? [] : [type]);

    private static FilterQuery Q(string[] roles, string[] types) => FilterQuery.Parse(roles, types);

    private static string[] Slugs(FilterResult r) => r.Projects.Select(p => p.Slug).ToArray();

    [Theory]
    [InlineData("Game designer", RoleGroup.Design)]
    [InlineData("concept artist", RoleGroup.Design)]
    [InlineData("Programmer", RoleGroup.Programming)]
    [InlineData("developer", RoleGroup.Programming)]
    [InlineData("3D artist", RoleGroup.Art)]
    [InlineData("Artist", RoleGroup.Art)]
    [InlineData("Sound designer", RoleGroup.Audio)]
    [InlineData("Composer", RoleGroup.Audio)]
    [InlineData("Project manager", RoleGroup.Management)]
    [InlineData("  SOUND DESIGNER ", RoleGroup.Audio)]
    public void Known_roles_map_to_their_group(string role, RoleGroup group) => Assert.Equal(group, RoleGroups.FromRole(role));

    [Theory]
    [InlineData("Wizard")]
    [InlineData("")]
    public void Unknown_roles_have_no_group(string role) => Assert.Null(RoleGroups.FromRole(role));

    [Theory]
    [InlineData("audio", "team", RoleGroup.Audio, ProjectType.Team)]
    [InlineData("AUDIO", "Thesis", RoleGroup.Audio, ProjectType.Thesis)]
    [InlineData(" art ", null, RoleGroup.Art, null)]
    [InlineData(null, "mod", null, ProjectType.Mod)]
    public void Valid_values_parse_case_insensitively(string? role, string? type, RoleGroup? expectedRole, ProjectType? expectedType)
    {
        var q = Q(role, type);

        Assert.Equal(expectedRole is null ? [] : [expectedRole.Value], q.Roles);
        Assert.Equal(expectedType is null ? [] : [expectedType.Value], q.Types);
    }

    [Theory]
    [InlineData("foo", "bar")]
    [InlineData("", "")]
    [InlineData("audio,art", "team,solo")]
    [InlineData("1", "0")]
    [InlineData("Game designer", "-1")]
    public void Unknown_or_invalid_values_are_ignored(string role, string type)
    {
        var q = Q(role, type);

        Assert.Empty(q.Roles);
        Assert.Empty(q.Types);
        Assert.False(q.IsActive);
    }

    [Fact]
    public void No_filter_returns_everything_in_order() => Assert.Equal(["a", "b", "c", "d"], Slugs(ProjectFilter.Apply(Sample, FilterQuery.None)));

    [Fact]
    public void Role_filter_matches_any_role_in_the_group() => Assert.Equal(["a", "d"], Slugs(ProjectFilter.Apply(Sample, Q("programming", null))));

    [Fact]
    public void Type_filter_matches_the_type() => Assert.Equal(["a", "c"], Slugs(ProjectFilter.Apply(Sample, Q(null, "team"))));

    [Fact]
    public void Role_and_type_combine_with_and() => Assert.Equal(["c"], Slugs(ProjectFilter.Apply(Sample, Q("audio", "team"))));

    [Fact]
    public void A_valid_filter_with_no_match_is_empty() => Assert.Empty(ProjectFilter.Apply(Sample, Q("management", "mod")).Projects);

    [Fact]
    public void Role_chips_exist_only_for_groups_present_in_fixed_order_and_skip_unknown_roles()
    {
        var chips = ProjectFilter.Apply(Sample, FilterQuery.None).RoleChips;

        Assert.Equal(["Design", "Programming", "Art", "Audio"], chips.Select(c => c.Label));
    }

    [Fact]
    public void Type_chips_exist_only_for_types_present_in_fixed_order()
    {
        var chips = ProjectFilter.Apply(Sample, FilterQuery.None).TypeChips;

        Assert.Equal(["Solo", "Team", "Mod"], chips.Select(c => c.Label));
    }

    [Fact]
    public void Chips_come_from_all_projects_not_the_filtered_ones()
    {
        var r = ProjectFilter.Apply(Sample, Q("audio", "solo"));

        Assert.Equal(["Design", "Programming", "Art", "Audio"], r.RoleChips.Select(c => c.Label));
        Assert.Equal(["Solo", "Team", "Mod"], r.TypeChips.Select(c => c.Label));
    }

    [Fact]
    public void Active_chip_is_marked_and_its_link_clears_its_own_group_but_keeps_the_other()
    {
        var r = ProjectFilter.Apply(Sample, Q("audio", "team"));

        var audio = Assert.Single(r.RoleChips, c => c.IsActive);
        Assert.Equal("Audio", audio.Label);
        Assert.Equal("/?type=team", audio.Href);
        var team = Assert.Single(r.TypeChips, c => c.IsActive);
        Assert.Equal("/?role=audio", team.Href);
    }

    [Fact]
    public void Inactive_chip_links_add_to_their_own_group_and_keep_the_other()
    {
        var r = ProjectFilter.Apply(Sample, Q("audio", "team"));

        Assert.Equal("/?role=design&role=audio&type=team", r.RoleChips.First(c => c.Label == "Design").Href);
        Assert.Equal("/?role=audio&type=team&type=mod", r.TypeChips.First(c => c.Label == "Mod").Href);
    }

    [Fact]
    public void Without_a_filter_chip_links_are_single_parameter_and_nothing_is_active()
    {
        var r = ProjectFilter.Apply(Sample, FilterQuery.None);

        Assert.All(r.RoleChips.Concat(r.TypeChips), c => Assert.False(c.IsActive));
        Assert.Equal("/?role=audio", r.RoleChips.First(c => c.Label == "Audio").Href);
        Assert.Equal("/?type=solo", r.TypeChips.First(c => c.Label == "Solo").Href);
    }

    [Fact]
    public void A_valid_value_with_no_chip_is_not_active_on_any_chip()
    {
        var r = ProjectFilter.Apply(Sample, Q("management", null));

        Assert.Empty(r.Projects);
        Assert.All(r.RoleChips, c => Assert.False(c.IsActive));
    }

    [Fact]
    public void Empty_input_gives_no_chips_and_no_projects()
    {
        var r = ProjectFilter.Apply([], Q("audio", "team"));

        Assert.Empty(r.Projects);
        Assert.Empty(r.RoleChips);
        Assert.Empty(r.TypeChips);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("audio ,art")]
    public void Blank_or_malformed_query_values_filter_nothing(string value)
    {
        var q = Q(value, value);

        Assert.False(q.IsActive);
    }

    [Fact]
    public void Thesis_gets_a_chip_only_when_a_thesis_project_exists_and_it_comes_last()
    {
        var withThesis = ProjectFilter.Apply([.. Sample, Make("t", ProjectType.Thesis, "Game designer")], FilterQuery.None).TypeChips;

        Assert.Equal(["Solo", "Team", "Mod", "Thesis"], withThesis.Select(c => c.Label));
        Assert.Equal("/?type=thesis", withThesis[^1].Href);
        Assert.DoesNotContain(ProjectFilter.Apply(Sample, FilterQuery.None).TypeChips, c => c.Label == "Thesis");
    }

    [Fact]
    public void Projects_with_only_unknown_roles_are_excluded_by_every_role_filter_but_kept_without_one()
    {
        var only = new[] { Make("w", ProjectType.Solo, "Wizard") };

        Assert.Single(ProjectFilter.Apply(only, FilterQuery.None).Projects);
        foreach (var group in Enum.GetValues<RoleGroup>())
        {
            Assert.Empty(ProjectFilter.Apply(only, Q(RoleGroups.QueryValue(group), null)).Projects);
        }
    }

    [Fact]
    public void Repeated_values_are_kept_deduplicated_and_in_chip_order()
    {
        var q = Q(["art", "AUDIO", " art ", "design"], ["thesis", "team", "solo", "Team"]);

        Assert.Equal([RoleGroup.Design, RoleGroup.Art, RoleGroup.Audio], q.Roles);
        Assert.Equal([ProjectType.Solo, ProjectType.Team, ProjectType.Thesis], q.Types);
        Assert.True(q.IsActive);
    }

    [Fact]
    public void A_valid_value_next_to_invalid_ones_still_filters()
    {
        var q = Q(["foo", "", "audio", "\t"], ["bar", "mod"]);

        Assert.Equal([RoleGroup.Audio], q.Roles);
        Assert.Equal([ProjectType.Mod], q.Types);
    }

    [Fact]
    public void All_invalid_repeated_values_mean_no_filter() => Assert.False(Q(["foo", "bar"], ["x", ""]).IsActive);

    [Fact]
    public void Null_value_lists_mean_no_filter() => Assert.False(FilterQuery.Parse(null, null).IsActive);

    [Fact]
    public void Repeated_roles_combine_with_or() => Assert.Equal(["b", "c"], Slugs(ProjectFilter.Apply(Sample, Q(["audio", "art"], []))));

    [Fact]
    public void Repeated_types_combine_with_or() => Assert.Equal(["a", "b", "c"], Slugs(ProjectFilter.Apply(Sample, Q([], ["team", "solo"]))));

    [Fact]
    public void Role_or_group_and_type_or_group_combine_with_and() =>
        Assert.Equal(["a", "b", "c"], Slugs(ProjectFilter.Apply(Sample, Q(["audio", "programming"], ["team", "solo"]))));

    [Fact]
    public void Audio_and_team_or_solo_is_audio_and_either_type() =>
        Assert.Equal(["b", "c"], Slugs(ProjectFilter.Apply(Sample, Q(["audio"], ["team", "solo"]))));

    [Fact]
    public void Several_chips_in_a_group_can_be_active_and_each_link_removes_only_its_own_value()
    {
        var r = ProjectFilter.Apply(Sample, Q(["audio", "art"], ["team"]));

        Assert.Equal(["Art", "Audio"], r.RoleChips.Where(c => c.IsActive).Select(c => c.Label));
        Assert.Equal("/?role=audio&type=team", r.RoleChips.First(c => c.Label == "Art").Href);
        Assert.Equal("/?role=art&type=team", r.RoleChips.First(c => c.Label == "Audio").Href);
        Assert.Equal("/?role=art&role=audio", r.TypeChips.First(c => c.Label == "Team").Href);
    }

    [Fact]
    public void Inactive_chip_adds_its_value_in_chip_order_keeping_other_values_and_group()
    {
        var r = ProjectFilter.Apply(Sample, Q(["audio"], ["team"]));

        Assert.Equal("/?role=design&role=audio&type=team", r.RoleChips.First(c => c.Label == "Design").Href);
        Assert.Equal("/?role=audio&type=solo&type=team", r.TypeChips.First(c => c.Label == "Solo").Href);
        Assert.Equal("/?role=audio&type=team&type=mod", r.TypeChips.First(c => c.Label == "Mod").Href);
    }

    [Fact]
    public void Href_is_stable_regardless_of_query_order()
    {
        var a = ProjectFilter.Apply(Sample, Q(["audio", "art"], ["team", "solo"]));
        var b = ProjectFilter.Apply(Sample, Q(["art", "audio"], ["solo", "team"]));

        Assert.Equal(a.RoleChips.Select(c => c.Href), b.RoleChips.Select(c => c.Href));
        Assert.Equal(a.TypeChips.Select(c => c.Href), b.TypeChips.Select(c => c.Href));
    }

    [Fact]
    public void Removing_the_last_value_of_both_groups_links_to_root()
    {
        var r = ProjectFilter.Apply(Sample, Q("audio", null));

        Assert.Equal("/", Assert.Single(r.RoleChips, c => c.IsActive).Href);
    }

    [Fact]
    public void Removing_the_middle_of_three_active_values_keeps_the_others_in_chip_order()
    {
        var r = ProjectFilter.Apply(Sample, Q(["audio", "design", "programming"], []));

        Assert.Equal("/?role=design&role=audio", r.RoleChips.First(c => c.Label == "Programming").Href);
        Assert.Equal("/?role=programming&role=audio", r.RoleChips.First(c => c.Label == "Design").Href);
    }

    [Fact]
    public void Thesis_or_another_type_matches_either_and_each_chip_removes_only_itself()
    {
        Project[] projects = [.. Sample, Make("t", ProjectType.Thesis, "Game designer")];
        var r = ProjectFilter.Apply(projects, Q([], ["thesis", "mod"]));

        Assert.Equal(["d", "t"], Slugs(r));
        Assert.Equal("/?type=mod", r.TypeChips.First(c => c.Label == "Thesis").Href);
        Assert.Equal("/?type=thesis", r.TypeChips.First(c => c.Label == "Mod").Href);
    }
}
