namespace Portfolio.Web.Content.Media;

/// <summary>Shared rule for project media: no symbolic link, junction or other reparse point on the path.</summary>
public static class LinkGuard
{
    /// <summary>
    /// True when none of the <paramref name="segments"/> (walked one by one below <paramref name="root"/>) is a link.
    /// Links are never followed, even when they point inside the project, because a chain of links can otherwise
    /// be made to resolve outside it. Unreadable entries count as links (refused).
    /// </summary>
    public static bool HasNoLinks(string root, IEnumerable<string> segments)
    {
        try
        {
            var current = root;
            foreach (var segment in segments)
            {
                current = Path.Combine(current, segment);
                FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
                if (entry.LinkTarget is not null || (entry.Exists && entry.Attributes.HasFlag(FileAttributes.ReparsePoint)))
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
