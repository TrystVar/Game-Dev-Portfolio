namespace Portfolio.Web.Content.Models;

public sealed record CvEntry
{
    public required string Title { get; init; }

    public required string Organisation { get; init; }

    public required string Place { get; init; }

    public required string Start { get; init; }

    public required string End { get; init; }

    public string? Note { get; init; }

    public IReadOnlyList<string> Points { get; init; } = [];

    public IReadOnlyList<string> Tags { get; init; } = [];
}
