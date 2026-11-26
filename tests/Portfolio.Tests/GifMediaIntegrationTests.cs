using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #38: the detail page renders a gif with its cover as the reduced-motion still. A gif without a cover cannot reach a page (full projects require a cover, minis show no media), so that branch is covered in MediaBlockTests.</summary>
public sealed class GifMediaIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-gif-" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public GifMediaIntegrationTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
        Add("with-cover", withCover: true);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
    }

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private void Add(string slug, bool withCover)
    {
        var dir = Path.Combine(_root, "projects", slug);
        Directory.CreateDirectory(dir);
        var cover = withCover ? "cover: cover.png\ncoverAlt: c\n" : "";
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {slug}\nslug: {slug}\ntagline: t\nroles: [Programming]\ntags: []\nteam: solo\nengine: e\ncontext: c\ntype: solo\nsize: full\n{cover}media:\n  - kind: gif\n    src: anim.gif\n    alt: moving\n---\nBody\n");
        File.WriteAllBytes(Path.Combine(dir, "anim.gif"), [0x47, 0x49, 0x46, 1]);
        if (withCover)
        {
            File.WriteAllBytes(Path.Combine(dir, "cover.png"), [0x89, 0x50, 0x4E, 0x47, 1]);
        }
    }

    [Fact]
    public async Task Gif_with_cover_renders_picture_with_reduced_motion_still()
    {
        using var client = _factory.CreateClient();

        var withCover = await client.GetStringAsync("/projects/with-cover");
        var picture = TestSite.Between(withCover, "<picture>", "</picture>");
        var source = Regex.Match(picture, @"<source\s([^>]*)>");
        Assert.True(source.Success);
        Assert.Equal("(prefers-reduced-motion: reduce)", TestSite.Attr(source.Groups[1].Value, "media"));
        Assert.Equal("/media/with-cover/cover.png", TestSite.Attr(source.Groups[1].Value, "srcset"));
        var img = Regex.Match(picture, @"<img\s([^>]*)>");
        Assert.Equal("/media/with-cover/anim.gif", TestSite.Attr(img.Groups[1].Value, "src"));
    }
}
