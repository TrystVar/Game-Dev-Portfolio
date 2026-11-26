namespace Portfolio.Web.Content.Models;

public sealed record SkillGroup
{
    public required string Group { get; init; }

    public IReadOnlyList<string> Items { get; init; } = [];
}
