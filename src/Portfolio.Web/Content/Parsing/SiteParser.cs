using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Parsing;

/// <summary>Reads <c>site.yml</c>.</summary>
public static class SiteParser
{
    public static ParseResult<SiteSettings> Parse(string file, string yaml)
    {
        var errors = new List<ContentError>();
        var root = YamlFields.Root(yaml, file, errors);
        if (root is null)
        {
            return new ParseResult<SiteSettings>(null, errors);
        }

        var name = root.RequiredString("name");
        var tagline = root.RequiredString("tagline");
        var intro = root.RequiredString("intro");
        var summary = root.OptionalString("summary")?.Trim();
        var eyebrow = root.OptionalString("eyebrow")?.Trim();
        var theme = root.OptionalEnum<SiteTheme>("theme");
        var home = root.OptionalEnum<HomeLayout>("home");
        var nav = root.Items("nav").Select(ReadNav).OfType<NavItem>().ToList();
        var social = root.Items("social").Select(ProjectParser.ReadLink).OfType<ProjectLink>().ToList();
        if (errors.Count > 0 || name is null || tagline is null || intro is null)
        {
            return new ParseResult<SiteSettings>(null, errors);
        }

        return new ParseResult<SiteSettings>(
            new SiteSettings { Name = name, Tagline = tagline, Intro = intro, Summary = string.IsNullOrEmpty(summary) ? null : summary, Eyebrow = string.IsNullOrEmpty(eyebrow) ? null : eyebrow, Theme = theme ?? SiteTheme.Dark, Home = home ?? HomeLayout.Projects, Nav = nav, Social = social },
            errors);
    }

    private static NavItem? ReadNav(YamlFields f)
    {
        var label = f.RequiredString("label");
        var path = f.RequiredString("path");
        return label is null || path is null ? null : new NavItem { Label = label, Path = path };
    }
}
