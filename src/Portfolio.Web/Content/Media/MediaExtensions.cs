namespace Portfolio.Web.Content.Media;

/// <summary>The one list of file extensions served as project media; shared by the media provider and content validation.</summary>
public static class MediaExtensions
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ".webp", ".jpg", ".jpeg", ".png", ".gif", ".mp4",
    };

    /// <summary>The allowed extensions, lower case, with the leading dot.</summary>
    public static IReadOnlyCollection<string> All => Allowed;

    /// <summary>True when the file name's extension is served (case-insensitive).</summary>
    public static bool IsAllowed(string fileName) => Allowed.Contains(Path.GetExtension(fileName));
}
