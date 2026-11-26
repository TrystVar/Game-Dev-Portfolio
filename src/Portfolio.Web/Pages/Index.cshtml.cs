using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class IndexModel(IContentStore content) : PageModel
{
    /// <summary>Visible full projects (the card grid), in the loader's order (featured, then order, then title).</summary>
    public IReadOnlyList<Project> FullProjects { get; } = content.Projects.Where(p => p.Size == ProjectSize.Full).ToList();

    /// <summary>Visible mini projects (capsules below the grid), in the loader's order.</summary>
    public IReadOnlyList<Project> MiniProjects { get; } = content.Projects.Where(p => p.Size == ProjectSize.Mini).ToList();

    /// <summary>The approved intro: the banner's lead line, or plain text when there is no summary.</summary>
    public string Intro { get; } = content.Site.Intro;

    /// <summary>The CV summary, trimmed. Null when blank, which omits the banner.</summary>
    public string? Summary { get; } = string.IsNullOrWhiteSpace(content.Site.Summary) ? null : content.Site.Summary.Trim();
}
