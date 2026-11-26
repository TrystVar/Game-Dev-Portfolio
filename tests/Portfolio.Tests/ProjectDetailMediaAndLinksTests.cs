using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;
using static Portfolio.Tests.DetailPageHarness;

namespace Portfolio.Tests;

/// <summary>Issue #27 sub-task C: detail page media block and link bar.</summary>
public sealed class ProjectDetailMediaAndLinksTests : IDisposable
{
    private readonly DetailPageHarness _site = new();

    public void Dispose() => _site.Dispose();

    private static Project Full(params ProjectMedia[] media) =>
        Make() with { Cover = "cover.webp", CoverAlt = "Cover alt", Media = media };

    private static ProjectMedia M(MediaKind kind, string src, string alt) => new() { Kind = kind, Src = src, Alt = alt };

    private static ProjectLink L(LinkKind kind, string label = "Label", string url = "https://example.com/x") =>
        new() { Kind = kind, Label = label, Url = url };

    [Fact]
    public void Helper_puts_cover_first_then_media_in_order_and_drops_duplicate_of_cover()
    {
        var items = MediaBlock.For(Full(M(MediaKind.Image, "cover.webp", "dup"), M(MediaKind.Gif, "a.gif", "A"), M(MediaKind.Video, "b.mp4", "B")));

        Assert.Equal(["/media/demo/cover.webp", "/media/demo/a.gif", "/media/demo/b.mp4"], items.Select(i => i.Src));
        Assert.Equal("/media/demo/cover.webp", items[2].Poster);
    }

    [Fact]
    public void Helper_returns_nothing_for_mini_even_with_cover_and_media()
    {
        var mini = Full(M(MediaKind.Image, "a.png", "A")) with { Size = ProjectSize.Mini };

        Assert.Empty(MediaBlock.For(mini));
    }

    [Fact]
    public void Helper_never_returns_empty_alt()
    {
        var items = MediaBlock.For(Full(M(MediaKind.Image, "a.png", " ")) with { CoverAlt = null });

        Assert.All(items, i => Assert.False(string.IsNullOrWhiteSpace(i.Alt)));
    }

    [Fact]
    public async Task Media_block_comes_after_the_header_and_before_the_facts_in_order()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Image, "shot.png", "Shot"), M(MediaKind.Gif, "loop.gif", "Loop")));

        var h1 = main.IndexOf("<h1", StringComparison.Ordinal);
        var cover = main.IndexOf("/media/demo/cover.webp", StringComparison.Ordinal);
        var shot = main.IndexOf("/media/demo/shot.png", StringComparison.Ordinal);
        var loop = main.IndexOf("/media/demo/loop.gif", StringComparison.Ordinal);
        var facts = main.IndexOf("project-facts", StringComparison.Ordinal);
        Assert.True(h1 < cover && cover < shot && shot < loop && loop < facts);
    }

    [Fact]
    public async Task Images_and_gifs_have_src_alt_size_and_lazy_loading()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Gif, "loop.gif", "A loop")));

        var imgs = Regex.Matches(main, @"<img\s[^>]*>").Select(m => m.Value).ToList();
        Assert.Equal(2, imgs.Count);
        Assert.Contains("alt=\"Cover alt\"", imgs[0]);
        Assert.Contains("alt=\"A loop\"", imgs[1]);
        Assert.All(imgs, i =>
        {
            Assert.Contains("width=\"1280\"", i);
            Assert.Contains("height=\"720\"", i);
            Assert.Contains("loading=\"lazy\"", i);
        });
    }

    [Fact]
    public async Task Cover_is_not_repeated_when_media_starts_with_the_same_file()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Image, "cover.webp", "Same")));

        Assert.Equal(1, Regex.Count(main, "/media/demo/cover.webp"));
    }

    [Fact]
    public async Task Empty_media_shows_only_the_cover()
    {
        var (_, main) = await _site.PageAsync(Full());

        Assert.Equal(1, Regex.Count(main, @"<img\s"));
        Assert.DoesNotContain("<video", main);
    }

    [Fact]
    public async Task Video_has_controls_no_autoplay_preload_none_cover_poster_and_label()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Video, "clip.mp4", "Clip of play")));

        var video = Regex.Match(main, @"<video\s[^>]*>").Value;
        Assert.Contains("controls", video);
        Assert.Contains("preload=\"none\"", video);
        Assert.Contains("poster=\"/media/demo/cover.webp\"", video);
        Assert.Contains("aria-label=\"Clip of play\"", video);
        Assert.Contains("playsinline", video);
        Assert.Contains("width=\"1280\"", video);
        Assert.Contains("height=\"720\"", video);
        Assert.DoesNotContain("autoplay", main, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(@"<source\s[^>]*src=""/media/demo/clip\.mp4""[^>]*type=""video/mp4""", main);
        Assert.Matches(@"<video[^>]*>.*<a [^>]*href=""/media/demo/clip\.mp4"".*</video>", main.ReplaceLineEndings(" "));
    }

    [Fact]
    public async Task Youtube_is_a_plain_new_tab_link_without_iframe_or_embed_request()
    {
        var url = "https://www.youtube.com/watch?v=abc123";
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Youtube, url, "Watch the trailer")));

        Assert.DoesNotContain("<iframe", main, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("youtube-nocookie", main);
        Assert.DoesNotContain("<script", main);
        var anchor = TestSite.Anchor().Matches(main).Single(a => a.Groups[1].Value.Contains("youtube.com"));
        Assert.Equal(url, TestSite.Attr(anchor.Groups[1].Value, "href"));
        Assert.Equal("_blank", TestSite.Attr(anchor.Groups[1].Value, "target"));
        Assert.Equal("noopener noreferrer", TestSite.Attr(anchor.Groups[1].Value, "rel"));
        Assert.Contains("Watch the trailer", anchor.Groups[2].Value);
    }

    [Fact]
    public async Task Youtube_item_uses_the_same_shared_link_markup_as_the_link_bar_and_is_not_boxed()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Youtube, "https://www.youtube.com/watch?v=abc123", "Watch the trailer")) with { Links = [L(LinkKind.Itch, "Play it", "https://example.com/play")] });

        var anchors = TestSite.Anchor().Matches(main).Where(a => a.Groups[1].Value.Contains("ext-link")).ToList();
        Assert.Equal(2, anchors.Count);
        var youtube = anchors.Single(a => a.Groups[1].Value.Contains("youtube.com"));
        var bar = anchors.Single(a => a.Groups[1].Value.Contains("example.com"));
        Assert.Equal("_blank", TestSite.Attr(youtube.Groups[1].Value, "target"));
        Assert.Equal("noopener noreferrer", TestSite.Attr(youtube.Groups[1].Value, "rel"));
        Assert.Contains("(opens in a new tab)", youtube.Groups[2].Value);
        Assert.Contains("ext-link__label", youtube.Groups[2].Value);
        Assert.Equal(2, Regex.Count(youtube.Groups[2].Value, @"<svg\s[^>]*aria-hidden=""true"""));

        // Same shape as the link bar anchor once the text, url and kind glyph are factored out.
        static string Shape(Match a) => Regex.Replace(Regex.Replace(Regex.Replace(a.Value, @"href=""[^""]*""", "href=\"\""), @"<svg.*?</svg>", "<svg/>", RegexOptions.Singleline), @"(<span class=""ext-link__label"">)[^<]*", "$1");
        Assert.Equal(Shape(bar), Shape(youtube));

        // The link is a plain inline link in the media section, not inside a media box.
        Assert.DoesNotMatch(@"<div class=""media-block__item"">\s*<a\s", main);
        Assert.Equal(1, Regex.Count(main, @"<img\s"));
        Assert.Equal(1, Regex.Count(main, @"class=""media-block__item"""));
    }

    [Theory]
    [InlineData("itch")]
    [InlineData("steam")]
    [InlineData("github")]
    public async Task Filled_glyphs_use_evenodd_so_cut_outs_stay_transparent(string glyph)
    {
        var kind = Enum.Parse<LinkKind>(glyph, ignoreCase: true);
        var (_, main) = await _site.PageAsync(Make() with { Links = [L(kind)] });

        var svg = Regex.Match(main, @"<svg\s[^>]*fill=""currentColor""[^>]*>.*?</svg>", RegexOptions.Singleline).Value;
        Assert.Matches(@"<path\s[^>]*fill-rule=""evenodd""", svg);
    }

    [Fact]
    public async Task Global_icon_class_is_not_used_by_markup_or_stylesheets()
    {
        var kinds = Enum.GetValues<LinkKind>();
        var (_, main) = await _site.PageAsync(Make() with { Links = kinds.Select(k => L(k)).ToList() });

        Assert.DoesNotMatch(@"class=""(?:[^""]*\s)?icon(?:\s[^""]*)?""", main);
        Assert.DoesNotMatch(@"class=""(?:[^""]*\s)?icon--", main);
        foreach (var css in Directory.EnumerateFiles(Path.Combine(RepoPaths.Wwwroot, "css"), "*.css"))
        {
            Assert.DoesNotMatch(@"\.icon(?![\w-])", File.ReadAllText(css));
        }
    }

    [Fact]
    public async Task Mini_project_renders_no_media_section_img_or_video_even_when_fields_are_set()
    {
        var mini = Full(M(MediaKind.Image, "a.png", "A"), M(MediaKind.Video, "b.mp4", "B")) with { Size = ProjectSize.Mini };
        var (_, main) = await _site.PageAsync(mini);

        Assert.DoesNotContain("<img", main);
        Assert.DoesNotContain("<video", main);
        Assert.DoesNotContain("media-block", main);
        Assert.DoesNotContain("/media/", main);
    }

    [Theory]
    [InlineData(LinkKind.Itch)]
    [InlineData(LinkKind.Steam)]
    [InlineData(LinkKind.Github)]
    [InlineData(LinkKind.Video)]
    [InlineData(LinkKind.Press)]
    [InlineData(LinkKind.Website)]
    [InlineData(LinkKind.Other)]
    public async Task Link_bar_renders_each_kind_with_icons_and_new_tab_attributes(LinkKind kind)
    {
        var (_, main) = await _site.PageAsync(Make() with { Links = [L(kind, "Go there", "https://example.com/go?a=1&b=2")] });

        var anchor = TestSite.Anchor().Matches(main).Single(a => a.Groups[1].Value.Contains("example.com"));
        var attrs = anchor.Groups[1].Value;
        Assert.Equal("https://example.com/go?a=1&amp;b=2", TestSite.Attr(attrs, "href"));
        Assert.Equal("_blank", TestSite.Attr(attrs, "target"));
        Assert.Equal("noopener noreferrer", TestSite.Attr(attrs, "rel"));
        var inner = anchor.Groups[2].Value;
        Assert.Contains("Go there", inner);
        Assert.Contains("(opens in a new tab)", inner);
        Assert.Equal(2, Regex.Count(inner, @"<svg\s[^>]*aria-hidden=""true""[^>]*focusable=""false"""));
        Assert.Contains("ext-link__icon--external", inner);
        Assert.DoesNotContain("<img", inner);
    }

    [Fact]
    public async Task Link_bar_kinds_use_different_glyphs()
    {
        var links = Enum.GetValues<LinkKind>().Select(k => L(k, k.ToString())).ToList();
        var (_, main) = await _site.PageAsync(Make() with { Links = links });

        var anchors = TestSite.Anchor().Matches(main).Where(a => a.Groups[1].Value.Contains("ext-link")).ToList();
        Assert.Equal(links.Count, anchors.Count);
        var glyphs = anchors.Select(a => Regex.Match(a.Groups[2].Value, @"<svg.*?</svg>", RegexOptions.Singleline).Value).ToList();
        Assert.Equal(glyphs.Count, glyphs.Distinct().Count());
    }

    [Fact]
    public async Task Link_bar_comes_after_what_i_learned_and_keeps_order()
    {
        var project = Make(body: "Text\n\n## What I learned\n\nLessons.") with { Links = [L(LinkKind.Itch, "First"), L(LinkKind.Github, "Second")] };
        var (_, main) = await _site.PageAsync(project);

        var learned = main.IndexOf("Lessons.", StringComparison.Ordinal);
        var first = main.IndexOf("First", StringComparison.Ordinal);
        var second = main.IndexOf("Second", StringComparison.Ordinal);
        Assert.True(learned < first && first < second);
    }

    [Fact]
    public async Task Empty_links_omit_the_link_bar()
    {
        var (_, main) = await _site.PageAsync(Make());

        Assert.DoesNotContain("link-bar", main);
        Assert.DoesNotContain("<svg", main);
    }

    [Fact]
    public async Task Page_with_media_and_links_makes_no_third_party_references()
    {
        var project = Full(M(MediaKind.Image, "a.png", "A"), M(MediaKind.Video, "b.mp4", "B")) with { Links = [L(LinkKind.Itch)] };
        var (html, _) = await _site.PageAsync(project);

        var subresources = Regex.Matches(html, @"<(?:img|source|video|script|iframe|link)\s[^>]*?(?:src|href|poster)=""([^""]+)""")
            .Select(m => m.Groups[1].Value)
            .Where(u => u.StartsWith("http", StringComparison.OrdinalIgnoreCase) || u.StartsWith("//", StringComparison.Ordinal));
        Assert.Empty(subresources);
    }

    [Fact]
    public async Task Every_real_full_project_shows_its_cover_and_all_media_urls_return_200()
    {
        var factory = _site.RealFactory();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var client = factory.CreateClient();

        foreach (var project in store.Projects)
        {
            var html = await client.GetStringAsync("/projects/" + project.Slug);
            var main = TestSite.Between(html, "<main", "</main>");
            if (project.Size == ProjectSize.Mini)
            {
                Assert.DoesNotContain("<img", main);
                Assert.DoesNotContain("<video", main);
                continue;
            }

            Assert.Contains($"/media/{project.Slug}/{project.Cover}", main);
            var urls = Regex.Matches(main, @"(?:src|poster)=""(/media/[^""]+)""").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.NotEmpty(urls);
            foreach (var url in urls)
            {
                Assert.True((await client.GetAsync(url)).StatusCode == HttpStatusCode.OK, $"{project.Slug}: {url}");
            }

            Assert.All(Regex.Matches(main, @"<img\s[^>]*>").Select(m => m.Value), i => Assert.Matches(@"alt=""[^""]+""", i));
            if (project.Links.Count > 0)
            {
                Assert.Contains("link-bar", main);
            }
        }
    }
}
