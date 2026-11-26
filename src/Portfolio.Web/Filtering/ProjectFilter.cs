using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Filtering;

/// <summary>Pure filtering: projects + query to the matching projects (order kept) and the chips available.</summary>
public static class ProjectFilter
{
    public static FilterResult Apply(IReadOnlyList<Project> projects, FilterQuery query)
    {
        var matches = projects.Where(p => Matches(p, query)).ToList();

        var presentRoles = projects.SelectMany(p => p.Roles).Select(RoleGroups.FromRole).OfType<RoleGroup>().ToHashSet();
        var presentTypes = projects.Select(p => p.Type).ToHashSet();

        var roleChips = Enum.GetValues<RoleGroup>().Where(presentRoles.Contains)
            .Select(g => Chip(g.ToString(), RoleGroups.QueryValue(g), query.Roles.Contains(g), Toggle(query.Roles, g), query.Types))
            .ToList();
        var typeChips = FilterQuery.TypeOrder.Where(presentTypes.Contains)
            .Select(t => Chip(t.ToString(), FilterQuery.TypeQueryValue(t), query.Types.Contains(t), query.Roles, Toggle(query.Types, t)))
            .ToList();

        return new FilterResult(matches, roleChips, typeChips);
    }

    /// <summary>The URL for a role and type selection (values in chip order); "/" when both are empty.</summary>
    public static string Href(IReadOnlyList<RoleGroup> roles, IReadOnlyList<ProjectType> types)
    {
        var parts = roles.OrderBy(r => r).Select(r => "role=" + RoleGroups.QueryValue(r))
            .Concat(FilterQuery.TypeOrder.Where(types.Contains).Select(t => "type=" + FilterQuery.TypeQueryValue(t)))
            .ToList();

        return parts.Count == 0 ? "/" : "/?" + string.Join('&', parts);
    }

    private static List<T> Toggle<T>(IReadOnlyList<T> values, T value) =>
        values.Contains(value) ? values.Where(v => !EqualityComparer<T>.Default.Equals(v, value)).ToList() : [.. values, value];

    private static FilterChip Chip(string label, string value, bool active, IReadOnlyList<RoleGroup> roles, IReadOnlyList<ProjectType> types) =>
        new(label, value, active, Href(roles, types));

    private static bool Matches(Project p, FilterQuery q) =>
        (q.Types.Count == 0 || q.Types.Contains(p.Type)) &&
        (q.Roles.Count == 0 || p.Roles.Any(r => RoleGroups.FromRole(r) is { } g && q.Roles.Contains(g)));
}
