using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;

namespace Portfolio.Tests;

/// <summary>Issue #38: a gif carries the cover as its reduced-motion still.</summary>
public sealed class MediaBlockTests
{
    private static Project Make(string? cover, params ProjectMedia[] media) => new()
    {
        Title = "T",
        Slug = "t",
        Tagline = "x",
        Roles = ["Programming"],
        Team = "x",
        Engine = "x",
        Context = "x",
        Type = ProjectType.Solo,
        Body = "x",
        Cover = cover,
        Media = media,
    };

    [Fact]
    public void Gif_gets_the_cover_as_its_still()
    {
        var items = MediaBlock.For(Make("cover.webp", new ProjectMedia { Kind = MediaKind.Gif, Src = "a.gif", Alt = "a" }));

        var gif = Assert.Single(items, i => i.Kind == MediaKind.Gif);
        Assert.Equal(MediaUrl.For("t", "cover.webp"), gif.Poster);
    }

    [Fact]
    public void Gif_without_a_cover_has_no_still()
    {
        var items = MediaBlock.For(Make(null, new ProjectMedia { Kind = MediaKind.Gif, Src = "a.gif", Alt = "a" }));

        Assert.Null(Assert.Single(items).Poster);
    }
}
