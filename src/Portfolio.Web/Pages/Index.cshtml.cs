using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class IndexModel(IContentStore content) : PageModel
{
    /// <summary>Visible projects in the loader's order (featured, then order, then title).</summary>
    public IReadOnlyList<Project> Projects { get; } = content.Projects;

    /// <summary>The approved intro: the banner's lead line, or plain text when there is no summary.</summary>
    public string Intro { get; } = content.Site.Intro;

    /// <summary>The CV summary, trimmed. Null when blank, which omits the banner.</summary>
    public string? Summary { get; } = string.IsNullOrWhiteSpace(content.Site.Summary) ? null : content.Site.Summary.Trim();
}
