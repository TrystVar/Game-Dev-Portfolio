namespace Portfolio.Web.Content.Models;

public sealed record LanguageSkill
{
    public required string Name { get; init; }

    public required string Level { get; init; }
}
