namespace Portfolio.Web.Content.Media;

/// <summary>The content folder path, so views can check for optional files.</summary>
public sealed record ContentRootPath(string Value);

/// <summary>Optional 640px-wide copy of a cover (<c>cover.webp</c> → <c>cover-640.webp</c>) used for a card's <c>srcset</c>.</summary>
public static class CoverVariant
{
    public static string? Find(ContentRootPath root, string folder, string cover)
    {
        var dot = cover.LastIndexOf('.');
        if (dot <= 0 || cover.Contains('/'))
        {
            return null;
        }

        var name = $"{cover[..dot]}-640{cover[dot..]}";
        return File.Exists(Path.Combine(root.Value, "projects", folder, name)) ? name : null;
    }
}
