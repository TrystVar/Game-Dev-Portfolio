namespace Portfolio.Web.Content.Models;

public sealed record SiteSettings
{
    public required string Name { get; init; }

    public required string Tagline { get; init; }

    public required string Intro { get; init; }

    public IReadOnlyList<NavItem> Nav { get; init; } = [];

    public IReadOnlyList<ProjectLink> Social { get; init; } = [];
}
