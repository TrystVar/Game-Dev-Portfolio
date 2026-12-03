namespace Portfolio.Web.Content.Models;

public sealed record SiteSettings
{
    public required string Name { get; init; }

    public required string Tagline { get; init; }

    public required string Intro { get; init; }

    /// <summary>Optional text for the home intro banner. Null when absent or blank.</summary>
    public string? Summary { get; init; }

    /// <summary>Optional short line above the home headline of the CV-first home. Null when absent or blank.</summary>
    public string? Eyebrow { get; init; }

    /// <summary>Optional public base URL (absolute http(s), no trailing slash) used for canonical, og:url and og:image. Null when absent.</summary>
    public string? Url { get; init; }

    /// <summary>Colour theme; <see cref="SiteTheme.Dark"/> when site.yml has no <c>theme</c>.</summary>
    public SiteTheme Theme { get; init; } = SiteTheme.Dark;

    /// <summary>Home page layout; <see cref="HomeLayout.Projects"/> when site.yml has no <c>home</c>.</summary>
    public HomeLayout Home { get; init; } = HomeLayout.Projects;

    public IReadOnlyList<NavItem> Nav { get; init; } = [];

    public IReadOnlyList<ProjectLink> Social { get; init; } = [];
}
