using Portfolio.Web.Content.Media;

namespace Portfolio.Tests;

public class MediaUrlTests
{
    [Theory]
    [InlineData("p", "cover.png", "/media/p/cover.png")]
    [InlineData("p", "shots/one.png", "/media/p/shots/one.png")]
    [InlineData("p", "a#b.png", "/media/p/a%23b.png")]
    [InlineData("p", "a?b.png", "/media/p/a%3Fb.png")]
    [InlineData("p", "a b.png", "/media/p/a%20b.png")]
    [InlineData("p", "100%.png", "/media/p/100%25.png")]
    [InlineData("p", "\u00e9.png", "/media/p/%C3%A9.png")]
    [InlineData("p", "sub dir/a#b?.png", "/media/p/sub%20dir/a%23b%3F.png")]
    [InlineData("my proj#1", "c.png", "/media/my%20proj%231/c.png")]
    public void For_encodes_each_segment_and_keeps_slashes_between_them(string slug, string file, string expected) =>
        Assert.Equal(expected, MediaUrl.For(slug, file));
}
