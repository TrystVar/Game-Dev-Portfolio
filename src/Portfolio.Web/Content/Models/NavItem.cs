namespace Portfolio.Web.Content.Models;

public sealed record NavItem
{
    public required string Label { get; init; }

    public required string Path { get; init; }
}
