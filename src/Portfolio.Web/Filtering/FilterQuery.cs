using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Filtering;

/// <summary>
/// A parsed <c>?role=&amp;type=</c> query. Each group holds its distinct valid values in chip order (they combine
/// with OR); the two groups combine with AND. Unknown or blank values are dropped one by one.
/// </summary>
public sealed record FilterQuery(IReadOnlyList<RoleGroup> Roles, IReadOnlyList<ProjectType> Types)
{
    /// <summary>Type chips and query output follow this order.</summary>
    public static IReadOnlyList<ProjectType> TypeOrder { get; } = [ProjectType.Solo, ProjectType.Team, ProjectType.Mod, ProjectType.Thesis];

    public static FilterQuery None { get; } = new([], []);

    public bool IsActive => Roles.Count > 0 || Types.Count > 0;

    public static FilterQuery Parse(IEnumerable<string?>? roles, IEnumerable<string?>? types)
    {
        var roleSet = (roles ?? []).Select(RoleGroups.FromQuery).OfType<RoleGroup>().ToHashSet();
        var typeSet = (types ?? []).Select(ParseType).OfType<ProjectType>().ToHashSet();
        return new FilterQuery(
            Enum.GetValues<RoleGroup>().Where(roleSet.Contains).ToList(),
            TypeOrder.Where(typeSet.Contains).ToList());
    }

    public static string TypeQueryValue(ProjectType type) => type.ToString().ToLowerInvariant();

    private static ProjectType? ParseType(string? value) => ParseEnum<ProjectType>(value);

    // Letters only: Enum.TryParse would also accept numeric strings ("1") and comma lists ("solo,mod").
    internal static T? ParseEnum<T>(string? value) where T : struct, Enum
    {
        var trimmed = value?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.All(char.IsAsciiLetter)
            && Enum.TryParse<T>(trimmed, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;
    }
}
