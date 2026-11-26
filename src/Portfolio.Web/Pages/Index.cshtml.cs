using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;
using Portfolio.Web.Filtering;

namespace Portfolio.Web.Pages;

public class IndexModel(IContentStore content) : PageModel
{
    /// <summary>Visible full projects matching the filter (the card grid), in the loader's order (featured, then order, then title).</summary>
    public IReadOnlyList<Project> FullProjects { get; private set; } = [];

    /// <summary>Visible mini projects matching the filter (capsules below the grid), in the loader's order.</summary>
    public IReadOnlyList<Project> MiniProjects { get; private set; } = [];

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
        FullProjects = result.Projects.Where(p => p.Size == ProjectSize.Full).ToList();
        MiniProjects = result.Projects.Where(p => p.Size == ProjectSize.Mini).ToList();
        RoleChips = result.RoleChips;
        TypeChips = result.TypeChips;
        IsFiltered = query.IsActive;
    }
}
