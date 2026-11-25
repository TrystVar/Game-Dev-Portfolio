namespace Portfolio.Web.Content.Models;

/// <summary>Entries are kept in file order (newest first); nothing re-sorts them.</summary>
public sealed record CvProfile
{
    public IReadOnlyList<CvEntry> Experience { get; init; } = [];

    public IReadOnlyList<CvEntry> Education { get; init; } = [];

    public IReadOnlyList<SkillGroup> Skills { get; init; } = [];

    public IReadOnlyList<LanguageSkill> Languages { get; init; } = [];
}
