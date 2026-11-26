using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>A content store that serves the real projects and CV but replaces the site settings.</summary>
internal sealed class SwappedSite(IContentStore inner, SiteSettings site) : IContentStore
{
    public IReadOnlyList<Project> Projects => inner.Projects;

    public CvProfile Cv => inner.Cv;

    public SiteSettings Site => site;

    public Project? GetProject(string slug) => inner.GetProject(slug);
}
