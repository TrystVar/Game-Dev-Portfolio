using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Media;

/// <summary>One thing to show in the detail page media block. <see cref="Src"/> is a site path, except for YouTube where it is the external URL.</summary>
public sealed record MediaBlockItem(MediaKind Kind, string Src, string Alt, string? Poster);

/// <summary>Decides what the detail page media block shows: the cover first, then <c>media[]</c> in order. Mini-projects show nothing.</summary>
public static class MediaBlock
{
    public static IReadOnlyList<MediaBlockItem> For(Project project)
    {
        if (project.Size == ProjectSize.Mini)
        {
            return [];
        }

        var items = new List<MediaBlockItem>();
        var hasCover = !string.IsNullOrWhiteSpace(project.Cover);
        var poster = hasCover ? MediaUrl.For(project.Slug, project.Cover!) : null;
        if (poster is not null)
        {
            items.Add(new MediaBlockItem(MediaKind.Image, poster, AltOrFallback(project.CoverAlt, project.Title), null));
        }

        foreach (var media in project.Media)
        {
            if (hasCover && media.Kind != MediaKind.Youtube && string.Equals(media.Src, project.Cover, StringComparison.Ordinal))
            {
                continue;
            }

            var src = media.Kind == MediaKind.Youtube ? media.Src : MediaUrl.For(project.Slug, media.Src);
            var usesPoster = media.Kind is MediaKind.Video or MediaKind.Gif;
            items.Add(new MediaBlockItem(media.Kind, src, AltOrFallback(media.Alt, project.Title), usesPoster ? poster : null));
        }

        return items;
    }

    private static string AltOrFallback(string? alt, string title) =>
        string.IsNullOrWhiteSpace(alt) ? title : alt;
}
