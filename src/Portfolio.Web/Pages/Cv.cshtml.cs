using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class CvModel(IContentStore store, IConfiguration configuration, IWebHostEnvironment environment) : PageModel
{
    public CvProfile Cv { get; } = store.Cv;

    /// <summary>The CV PDF, or null when it is not uploaded (the download button is then not shown).</summary>
    public CvPdf? Pdf { get; private set; }

    public void OnGet() =>
        Pdf = CvPdf.Find(ProjectMediaExtensions.ResolveContentRoot(configuration, environment.ContentRootPath));
}
