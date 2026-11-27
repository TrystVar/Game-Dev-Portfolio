using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class CvModel(IContentStore store, IConfiguration configuration, IWebHostEnvironment environment) : PageModel
{
    public CvProfile Cv { get; } = store.Cv;

    /// <summary>Meta description built from the site name and tagline.</summary>
    public string Description { get; } = $"CV of {store.Site.Name}, {LowerFirst(store.Site.Tagline)}: experience, education and skills.";

    private static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>The CV PDF, or null when it is not uploaded (the download button is then not shown).</summary>
    public CvPdf? Pdf { get; private set; }

    public void OnGet() =>
        Pdf = CvPdf.Find(ProjectMediaExtensions.ResolveContentRoot(configuration, environment.ContentRootPath));
}
