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
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".webp", ".jpg", ".jpeg", ".png", ".gif", ".mp4",
    };

    private static readonly char[] ForbiddenChars = ['\\', ':', '\0'];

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
        if (string.IsNullOrEmpty(subpath) || subpath.IndexOfAny(ForbiddenChars) >= 0)
        {
            return false;
        }

        var segments = subpath.TrimStart('/').Split('/');
        if (segments.Length < 2 || segments.Any(s => s.Length == 0 || s.StartsWith('.') || s.StartsWith('_')))
        {
            return false;
        }

        return AllowedExtensions.Contains(Path.GetExtension(segments[^1]))
            && _isVisibleSlug(segments[0])
            && HasNoLinks(segments);
    }

    /// <summary>
    /// Refuses any symbolic link, junction or other reparse point on the way to the file (the slug folder,
    /// every folder below it, and the file itself). Links are never followed, even when they point inside
    /// the project, because a chain of links can otherwise be made to resolve outside it.
    /// </summary>
    private bool HasNoLinks(string[] segments)
    {
        try
        {
            var current = _projectsRoot;
            foreach (var segment in segments)
            {
                current = Path.Combine(current, segment);
                FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
                if (entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
