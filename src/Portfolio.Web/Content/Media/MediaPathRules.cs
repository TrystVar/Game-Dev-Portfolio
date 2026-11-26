namespace Portfolio.Web.Content.Media;

/// <summary>The one rule for which path segments may be served as project media; shared by the media provider and content validation so they cannot drift.</summary>
public static class MediaPathRules
{
    private static readonly char[] ForbiddenChars = ['\\', ':', '\0'];

    /// <summary>True when the segment is non-empty, does not start with '.' or '_', and has no backslash, colon or NUL.</summary>
    public static bool IsServableSegment(string segment) =>
        segment.Length > 0
        && segment[0] != '.'
        && segment[0] != '_'
        && segment.IndexOfAny(ForbiddenChars) < 0;

    /// <summary>True when every segment passes <see cref="IsServableSegment"/>.</summary>
    public static bool AreServableSegments(IEnumerable<string> segments) => segments.All(IsServableSegment);
}
