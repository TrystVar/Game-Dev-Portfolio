namespace Portfolio.Web.Content.Models;

public sealed record ProjectLink
{
    public required string Label { get; init; }

    public required string Url { get; init; }

    public required LinkKind Kind { get; init; }
}
