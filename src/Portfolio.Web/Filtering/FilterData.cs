using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Filtering;

/// <summary>The per-project values filter.js reads from <c>data-roles</c> and <c>data-type</c>, in the same names the query string uses.</summary>
public static class FilterData
{
    /// <summary>The distinct role groups of a project (space-separated, chip order); unknown roles produce none.</summary>
    public static string Roles(Project project) =>
        string.Join(' ', project.Roles.Select(RoleGroups.FromRole).OfType<RoleGroup>().Distinct().Order().Select(RoleGroups.QueryValue));

    /// <summary>The project's type in query-string form.</summary>
    public static string Type(Project project) => FilterQuery.TypeQueryValue(project.Type);
}
