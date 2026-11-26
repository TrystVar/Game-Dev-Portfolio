namespace Portfolio.Web.Content.Media;

/// <summary>Builds the public site path for a project media file; every segment is URL-encoded so names with '#', '?' or spaces survive.</summary>
public static class MediaUrl
{
    public static string For(string slug, string file) =>
        $"{ProjectMediaExtensions.RequestPath}/{Uri.EscapeDataString(slug)}/{string.Join('/', file.Split('/').Select(Uri.EscapeDataString))}";
}
