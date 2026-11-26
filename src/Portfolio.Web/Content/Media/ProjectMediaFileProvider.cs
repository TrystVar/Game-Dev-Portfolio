using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace Portfolio.Web.Content.Media;

/// <summary>
/// Read-only view of <c>content/projects/&lt;slug&gt;/</c> that exposes only media files of visible projects.
/// Paths look like <c>/&lt;slug&gt;/&lt;file&gt;</c>; anything else (index.md, other file types, hidden or
/// <c>_</c> folders, draft projects, traversal attempts, symbolic links or junctions anywhere on the path)
/// is reported as not found.
/// </summary>
public sealed class ProjectMediaFileProvider : IFileProvider, IDisposable
{
    private readonly string _projectsRoot;
    private readonly PhysicalFileProvider _inner;
    private readonly Func<string, bool> _isVisibleSlug;

    /// <param name="projectsRoot">An existing <c>content/projects</c> folder.</param>
    /// <param name="isVisibleSlug">True when the folder name belongs to a shown (non-draft) project whose slug equals that folder name.</param>
    public ProjectMediaFileProvider(string projectsRoot, Func<string, bool> isVisibleSlug)
    {
        _projectsRoot = Path.GetFullPath(projectsRoot);
        _inner = new PhysicalFileProvider(projectsRoot);
        _isVisibleSlug = isVisibleSlug;
    }

    public IFileInfo GetFileInfo(string subpath)
    {
        return IsServable(subpath) ? _inner.GetFileInfo(subpath) : new NotFoundFileInfo(subpath);
    }

    public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;

    public IChangeToken Watch(string filter) => NullChangeToken.Singleton;

    public void Dispose() => _inner.Dispose();

    private bool IsServable(string subpath)
    {
        if (string.IsNullOrEmpty(subpath))
        {
            return false;
        }

        var segments = subpath.TrimStart('/').Split('/');
        if (segments.Length < 2 || !MediaPathRules.AreServableSegments(segments))
        {
            return false;
        }

        return MediaExtensions.IsAllowed(segments[^1])
            && _isVisibleSlug(segments[0])
            && LinkGuard.HasNoLinks(_projectsRoot, segments);
    }
}
