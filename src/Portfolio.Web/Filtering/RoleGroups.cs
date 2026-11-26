namespace Portfolio.Web.Filtering;

/// <summary>The fixed role-to-group map (design doc, "Roles to filter groups") and the query-string names of the groups.</summary>
public static class RoleGroups
{
    private static readonly Dictionary<string, RoleGroup> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["game designer"] = RoleGroup.Design,
        ["concept artist"] = RoleGroup.Design,
        ["programmer"] = RoleGroup.Programming,
        ["developer"] = RoleGroup.Programming,
        ["3d artist"] = RoleGroup.Art,
        ["artist"] = RoleGroup.Art,
        ["sound designer"] = RoleGroup.Audio,
        ["composer"] = RoleGroup.Audio,
        ["project manager"] = RoleGroup.Management,
    };

    /// <summary>The group of a role (case-insensitive, trimmed), or null for an unknown role.</summary>
    public static RoleGroup? FromRole(string role) => Map.TryGetValue(role.Trim(), out var group) ? group : null;

    /// <summary>The group named by a query value such as "audio" (case-insensitive, trimmed), or null.</summary>
    public static RoleGroup? FromQuery(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "design" => RoleGroup.Design,
        "programming" => RoleGroup.Programming,
        "art" => RoleGroup.Art,
        "audio" => RoleGroup.Audio,
        "management" => RoleGroup.Management,
        _ => null,
    };

    public static string QueryValue(RoleGroup group) => group.ToString().ToLowerInvariant();
}
