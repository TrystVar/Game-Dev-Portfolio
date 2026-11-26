using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages;

public class CvModel(IContentStore store) : PageModel
{
    public CvProfile Cv { get; } = store.Cv;

    public void OnGet()
    {
    }
}
