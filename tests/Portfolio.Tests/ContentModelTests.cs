using Portfolio.Web.Content.Models;

namespace Portfolio.Tests;

public class ContentModelTests
{
    private static Project MinimalProject() => new()
    {
        Title = "Template",
        Slug = "template",
        Tagline = "One line.",
        Roles = ["game designer"],
        Team = "solo",
        Engine = "Godot",
        Context = "Personal project",
        Type = ProjectType.Solo,
        Cover = "cover.webp",
        CoverAlt = "Cover art",
        Body = "",
    };

    [Fact]
    public void Project_optional_fields_default_to_absent_or_empty()
    {
        var project = MinimalProject();

        Assert.Equal(ProjectSize.Full, project.Size);
        Assert.Null(project.Year);
        Assert.Null(project.Order);
        Assert.False(project.Featured);
        Assert.False(project.Draft);
        Assert.Empty(project.Tags);
        Assert.Empty(project.Highlights);
        Assert.Empty(project.Media);
        Assert.Empty(project.Links);
    }

    [Fact]
    public void Cv_entry_optional_fields_default_to_absent_or_empty()
    {
        var entry = new CvEntry
        {
            Title = "Role",
            Organisation = "Org",
            Place = "Place",
            Start = "2024",
            End = "2025",
        };

        Assert.Null(entry.Note);
        Assert.Empty(entry.Points);
        Assert.Empty(entry.Tags);
        Assert.Empty(new CvProfile().Experience);
        Assert.Empty(new CvProfile().Education);
        Assert.Empty(new CvProfile().Skills);
        Assert.Empty(new CvProfile().Languages);
    }

    [Fact]
    public void Site_settings_hold_nav_and_social_links()
    {
        var site = new SiteSettings
        {
            Name = "Name",
            Tagline = "Tagline",
            Intro = "Intro",
            Nav = [new NavItem { Label = "CV", Path = "/cv" }],
            Social = [new ProjectLink { Label = "itch.io", Url = "https://example.com", Kind = LinkKind.Itch }],
        };

        Assert.Equal("Tagline", site.Tagline);
        Assert.Equal("/cv", Assert.Single(site.Nav).Path);
        Assert.Equal(LinkKind.Itch, Assert.Single(site.Social).Kind);
    }
}
