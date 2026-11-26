using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class IndexModel(IContentStore content) : PageModel
{
    /// <summary>Visible projects in the loader's order (featured, then order, then title).</summary>
    public IReadOnlyList<Project> Projects { get; } = content.Projects;
}
