using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Filtering;

/// <summary>The projects matching a <see cref="FilterQuery"/>, plus the role and type filter chips.</summary>
public sealed record FilterResult(
    IReadOnlyList<Project> Projects,
    IReadOnlyList<FilterChip> RoleChips,
    IReadOnlyList<FilterChip> TypeChips);
