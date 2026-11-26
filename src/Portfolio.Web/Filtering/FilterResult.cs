using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Filtering;

public sealed record FilterResult(
    IReadOnlyList<Project> Projects,
    IReadOnlyList<FilterChip> RoleChips,
    IReadOnlyList<FilterChip> TypeChips);
