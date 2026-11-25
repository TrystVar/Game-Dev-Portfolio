using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Repository;

/// <summary>Read-only view of all content, loaded once at startup. Drafts are never in it.</summary>
public interface IContentStore
{
    /// <summary>Visible projects: featured first, then by <c>order</c> (unset last), then by title.</summary>
    IReadOnlyList<Project> Projects { get; }

    CvProfile Cv { get; }

    SiteSettings Site { get; }

    Project? GetProject(string slug);
}
