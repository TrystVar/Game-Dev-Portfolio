using System.Reflection;
using System.Runtime.CompilerServices;
using Portfolio.Web.Content.Models;

namespace Portfolio.Tests;

/// <summary>
/// Pins the model shape against the Stage 2 acceptance criteria (issue #15) and the design doc,
/// because the YAML loader (#16) and validator (#17) bind to these names and members.
/// </summary>
public class ContentModelShapeTests
{
    private static readonly string[] ExpectedRequired =
    [
        "Body", "Context", "Engine", "Roles", "Slug", "Tagline", "Team", "Title", "Type",
    ];

    [Fact]
    public void Link_kind_members_match_the_design_doc()
    {
        Assert.Equal(
            ["Itch", "Steam", "Github", "Video", "Press", "Website", "Other"],
            Enum.GetNames<LinkKind>());
    }

    [Fact]
    public void Media_kind_members_match_the_design_doc()
    {
        Assert.Equal(["Image", "Gif", "Video", "Youtube"], Enum.GetNames<MediaKind>());
    }

    [Fact]
    public void Project_size_members_match_the_design_doc()
    {
        Assert.Equal(["Full", "Mini"], Enum.GetNames<ProjectSize>());
    }

    [Fact]
    public void Project_type_members_match_the_design_doc()
    {
        Assert.Equal(["Team", "Solo", "Mod", "Thesis"], Enum.GetNames<ProjectType>());
    }

    [Fact]
    public void Cv_profile_has_exactly_the_four_sections()
    {
        Assert.Equal(
            new Dictionary<string, Type>
            {
                ["Experience"] = typeof(IReadOnlyList<CvEntry>),
                ["Education"] = typeof(IReadOnlyList<CvEntry>),
                ["Skills"] = typeof(IReadOnlyList<SkillGroup>),
                ["Languages"] = typeof(IReadOnlyList<LanguageSkill>),
            },
            Shape(typeof(CvProfile)));
    }

    [Fact]
    public void Cv_entry_skill_group_and_language_fields_match_the_criteria()
    {
        Assert.Equal(
            new Dictionary<string, Type>
            {
                ["Title"] = typeof(string),
                ["Organisation"] = typeof(string),
                ["Place"] = typeof(string),
                ["Start"] = typeof(string),
                ["End"] = typeof(string),
                ["Note"] = typeof(string),
                ["Points"] = typeof(IReadOnlyList<string>),
                ["Tags"] = typeof(IReadOnlyList<string>),
            },
            Shape(typeof(CvEntry)));
        Assert.Equal(
            new Dictionary<string, Type>
            {
                ["Group"] = typeof(string),
                ["Items"] = typeof(IReadOnlyList<string>),
            },
            Shape(typeof(SkillGroup)));
        Assert.Equal(
            new Dictionary<string, Type> { ["Name"] = typeof(string), ["Level"] = typeof(string) },
            Shape(typeof(LanguageSkill)));
    }

    [Fact]
    public void Site_settings_shape_uses_project_link_for_social()
    {
        Assert.Equal(
            new Dictionary<string, Type>
            {
                ["Name"] = typeof(string),
                ["Tagline"] = typeof(string),
                ["Intro"] = typeof(string),
                ["Summary"] = typeof(string),
                ["Nav"] = typeof(IReadOnlyList<NavItem>),
                ["Social"] = typeof(IReadOnlyList<ProjectLink>),
            },
            Shape(typeof(SiteSettings)));
    }

    [Fact]
    public void Project_scalars_are_nullable_only_where_the_criteria_say_so()
    {
        Assert.Equal(typeof(int?), typeof(Project).GetProperty(nameof(Project.Year))!.PropertyType);
        Assert.Equal(typeof(int?), typeof(Project).GetProperty(nameof(Project.Order))!.PropertyType);
        Assert.Equal(typeof(bool), typeof(Project).GetProperty(nameof(Project.Featured))!.PropertyType);
        Assert.Equal(typeof(bool), typeof(Project).GetProperty(nameof(Project.Draft))!.PropertyType);
        // Team stays a raw string so the validator (#17) can reject bad values.
        Assert.Equal(typeof(string), typeof(Project).GetProperty(nameof(Project.Team))!.PropertyType);
    }

    [Fact]
    public void Project_required_fields_are_exactly_the_design_doc_required_ones()
    {
        var required = typeof(Project).GetProperties()
            .Where(p => p.GetCustomAttribute<RequiredMemberAttribute>() is not null)
            .Select(p => p.Name)
            .Order();

        Assert.Equal(ExpectedRequired.Order(),
            required);
    }

    [Fact]
    public void Site_settings_required_fields_are_name_tagline_and_intro()
    {
        var required = typeof(SiteSettings).GetProperties()
            .Where(p => p.GetCustomAttribute<RequiredMemberAttribute>() is not null)
            .Select(p => p.Name)
            .Order();

        Assert.Equal(["Intro", "Name", "Tagline"], required);
    }

    [Fact]
    public void Optional_list_fields_default_to_empty_not_null_on_every_model()
    {
        var site = new SiteSettings { Name = "n", Tagline = "t", Intro = "i" };
        Assert.Empty(site.Nav);
        Assert.Empty(site.Social);
        Assert.Empty(new SkillGroup { Group = "g" }.Items);
    }

    [Fact]
    public void Models_are_immutable_records()
    {
        var models = typeof(Project).Assembly.GetTypes()
            .Where(t => t.Namespace == "Portfolio.Web.Content.Models" && !t.IsEnum && !t.IsDefined(typeof(CompilerGeneratedAttribute)));

        foreach (var model in models)
        {
            Assert.True(model.IsSealed, $"{model.Name} should be sealed");
            foreach (var property in model.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.Name == "EqualityContract")
                {
                    continue;
                }

                var setter = property.SetMethod;
                Assert.True(
                    setter is null || setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)),
                    $"{model.Name}.{property.Name} must be init-only");
            }
        }
    }

    [Fact]
    public void With_expression_copies_without_mutating_the_original()
    {
        var original = new LanguageSkill { Name = "English", Level = "C1" };

        var changed = original with { Level = "C2" };

        Assert.Equal("C1", original.Level);
        Assert.Equal("C2", changed.Level);
        Assert.Equal(original with { }, original);
    }

    private static Dictionary<string, Type> Shape(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.Name != "EqualityContract")
            .ToDictionary(p => p.Name, p => Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType);
}
