using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;
using Portfolio.Web.Filtering;

namespace Portfolio.Web.Pages;

public class IndexModel(IContentStore content) : PageModel
{
    /// <summary>All visible full projects (the card grid), in the loader's order (featured, then order, then title). Non-matching ones are rendered <c>hidden</c> so filter.js can reveal them.</summary>
    public IReadOnlyList<Project> FullProjects { get; private set; } = [];

    /// <summary>All visible mini projects (capsules below the grid), in the loader's order. Non-matching ones are rendered <c>hidden</c>.</summary>
    public IReadOnlyList<Project> MiniProjects { get; private set; } = [];

    /// <summary>Slugs of the projects that match the current filter.</summary>
    public IReadOnlySet<string> MatchingSlugs { get; private set; } = new HashSet<string>();

    /// <summary>The valid role groups in the query (space-separated), kept by filter.js even when no chip exists for them.</summary>
    public string ActiveRoles { get; private set; } = "";

    /// <summary>The valid types in the query (space-separated).</summary>
    public string ActiveTypes { get; private set; } = "";

    public IReadOnlyList<FilterChip> RoleChips { get; private set; } = [];

    public IReadOnlyList<FilterChip> TypeChips { get; private set; } = [];

    /// <summary>True when at least one valid role or type filter is applied.</summary>
    public bool IsFiltered { get; private set; }

    /// <summary>The approved intro: the banner's lead line, or plain text when there is no summary.</summary>
    public string Intro { get; } = content.Site.Intro;

    /// <summary>The CV summary, trimmed. Null when blank, which omits the banner.</summary>
    public string? Summary { get; } = string.IsNullOrWhiteSpace(content.Site.Summary) ? null : content.Site.Summary.Trim();

    public void OnGet(string[]? role, string[]? type)
    {
        var query = FilterQuery.Parse(role, type);
        var result = ProjectFilter.Apply(content.Projects, query);
        FullProjects = content.Projects.Where(p => p.Size == ProjectSize.Full).ToList();
        MiniProjects = content.Projects.Where(p => p.Size == ProjectSize.Mini).ToList();
        MatchingSlugs = result.Projects.Select(p => p.Slug).ToHashSet();
        ActiveRoles = string.Join(' ', query.Roles.Select(RoleGroups.QueryValue));
        ActiveTypes = string.Join(' ', query.Types.Select(FilterQuery.TypeQueryValue));
        RoleChips = result.RoleChips;
        TypeChips = result.TypeChips;
        IsFiltered = query.IsActive;
    }
}
