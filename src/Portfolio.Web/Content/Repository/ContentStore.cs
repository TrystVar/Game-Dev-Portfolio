using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Repository;

internal sealed class ContentStore(IEnumerable<Project> projects, CvProfile cv, SiteSettings site) : IContentStore
{
    public IReadOnlyList<Project> Projects { get; } = projects
        .OrderByDescending(p => p.Featured)
        .ThenBy(p => p.Order ?? int.MaxValue)
        .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public CvProfile Cv { get; } = cv;

    public SiteSettings Site { get; } = site;

    public Project? GetProject(string slug) =>
        Projects.FirstOrDefault(p => string.Equals(p.Slug, slug, StringComparison.Ordinal));
}
