using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;
using static Portfolio.Tests.DetailPageHarness;

namespace Portfolio.Tests;

/// <summary>Issue #27 sub-task C: edge and failure cases for the media block and link bar.</summary>
public sealed class ProjectDetailMediaAndLinksEdgeCaseTests : IDisposable
{
    private const string Nasty = "<b>x</b> & \"q\" 'a' <script>alert(1)</script>";

    private readonly DetailPageHarness _site = new();

    public void Dispose() => _site.Dispose();

    private static Project Full(params ProjectMedia[] media) =>
        Make() with { Cover = "cover.webp", CoverAlt = "Cover alt", Media = media };

    private static ProjectMedia M(MediaKind kind, string src, string alt) => new() { Kind = kind, Src = src, Alt = alt };

    private static ProjectLink L(LinkKind kind, string label = "Label", string url = "https://example.com/x") =>
        new() { Kind = kind, Label = label, Url = url };

    private static void AssertEscaped(string html)
    {
        Assert.DoesNotContain("<b>x</b>", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
    }

    [Fact]
    public async Task Link_label_is_html_escaped()
    {
        var (_, main) = await _site.PageAsync(Make() with { Links = [L(LinkKind.Website, Nasty)] });

        AssertEscaped(main);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt; &amp; &quot;q&quot;", main);
        Assert.Single(TestSite.Anchor().Matches(main), a => a.Groups[1].Value.Contains("ext-link"));
    }

    [Fact]
    public async Task Link_url_with_quote_and_angle_brackets_cannot_break_out_of_the_href()
    {
        var url = "https://example.com/?a=\"onmouseover=\"alert(1)&b=<i>";
        var (_, main) = await _site.PageAsync(Make() with { Links = [L(LinkKind.Other, "Odd", url)] });

        Assert.DoesNotContain("\"onmouseover=", main);
        Assert.DoesNotContain("<i>", main);
        Assert.Single(TestSite.Anchor().Matches(main), a => a.Groups[1].Value.Contains("ext-link"));
    }

    [Fact]
    public async Task Image_alt_and_video_label_are_html_escaped()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Image, "a.png", Nasty), M(MediaKind.Video, "b.mp4", Nasty)));

        AssertEscaped(main);
        Assert.Equal(2, Regex.Count(main, @"<img\s[^>]*alt=""[^""]*&quot;q&quot;[^""]*""") + Regex.Count(main, @"<video\s[^>]*aria-label=""[^""]*&quot;q&quot;[^""]*"""));
    }

    [Fact]
    public async Task Youtube_alt_text_is_html_escaped()
    {
        var (_, main) = await _site.PageAsync(Full(M(MediaKind.Youtube, "https://www.youtube.com/watch?v=a", Nasty)));

        AssertEscaped(main);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", main);
    }

    [Fact]
    public async Task Cover_alt_and_media_alt_fall_back_to_the_title_when_empty_or_blank()
    {
        var project = Full(M(MediaKind.Image, "a.png", ""), M(MediaKind.Video, "b.mp4", "  ")) with { CoverAlt = "", Title = "My Title" };
        var (_, main) = await _site.PageAsync(project);

        Assert.Equal(2, Regex.Count(main, @"<img\s[^>]*alt=""My Title"""));
        Assert.Contains("aria-label=\"My Title\"", main);
        Assert.DoesNotContain("alt=\"\"", main);
    }

    [Fact]
    public async Task All_kinds_on_one_page_render_in_order_with_two_decorative_glyphs_each()
    {
        var kinds = Enum.GetValues<LinkKind>();
        var links = kinds.Select((k, i) => L(k, "Link" + i, "https://example.com/" + i)).ToList();
        var (_, main) = await _site.PageAsync(Make() with { Links = links });

        var anchors = TestSite.Anchor().Matches(main).Where(a => a.Groups[1].Value.Contains("ext-link")).ToList();
        Assert.Equal(links.Count, anchors.Count);
        Assert.Equal(links.Select(l => l.Url), anchors.Select(a => TestSite.Attr(a.Groups[1].Value, "href")));

        // Each link has its kind glyph plus the external marker; every svg on the page is decorative.
        var svgs = Regex.Count(main, "<svg");
        Assert.Equal(kinds.Length * 2, svgs);
        Assert.Equal(svgs, Regex.Count(main, @"<svg\s[^>]*aria-hidden=""true"""));
    }

    [Fact]
    public async Task Duplicate_links_are_each_rendered()
    {
        var link = L(LinkKind.Itch, "Same", "https://example.com/same");
        var (_, main) = await _site.PageAsync(Make() with { Links = [link, link] });

        Assert.Equal(2, TestSite.Anchor().Matches(main).Count(a => a.Groups[1].Value.Contains("https://example.com/same")));
    }

    [Fact]
    public async Task Many_media_items_keep_their_order_after_the_cover()
    {
        var media = Enumerable.Range(0, 40).Select(i => i % 2 == 0 ? M(MediaKind.Image, $"s{i:00}.png", "I" + i) : M(MediaKind.Gif, $"s{i:00}.gif", "G" + i)).ToArray();
        var (_, main) = await _site.PageAsync(Full(media));

        var srcs = Regex.Matches(main, @"<img\s[^>]*src=""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
        var expected = media.Select(m => "/media/demo/" + m.Src).Prepend("/media/demo/cover.webp").ToList();
        Assert.Equal(expected, srcs);
    }

    [Fact]
    public async Task Full_project_without_a_cover_shows_media_without_a_poster()
    {
        var project = Make() with { Cover = null, CoverAlt = null, Media = [M(MediaKind.Video, "b.mp4", "Clip"), M(MediaKind.Image, "a.png", "A")] };
        var (_, main) = await _site.PageAsync(project);

        Assert.Equal(1, Regex.Count(main, @"<img\s"));
        Assert.DoesNotContain("poster=", main);
        Assert.True(main.IndexOf("b.mp4", StringComparison.Ordinal) < main.IndexOf("a.png", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Full_project_with_no_cover_and_no_media_has_no_media_section()
    {
        var (_, main) = await _site.PageAsync(Make() with { Cover = null, CoverAlt = null });

        Assert.DoesNotContain("media-block", main);
        Assert.DoesNotContain("<img", main);
    }

    [Fact]
    public async Task Media_file_names_with_spaces_and_specials_are_url_encoded()
    {
        var project = Full(M(MediaKind.Image, "my shot#1.png", "Shot"));
        var (_, main) = await _site.PageAsync(project);

        Assert.Contains("src=\"/media/demo/my%20shot%231.png\"", main);
    }

    [Fact]
    public async Task Youtube_media_keeps_its_external_url_and_adds_no_media_request()
    {
        var (html, main) = await _site.PageAsync(Full(M(MediaKind.Youtube, "https://youtu.be/abc", "Trailer")));

        Assert.DoesNotContain("<embed", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/media/demo/https", main);
        Assert.Equal(1, Regex.Count(main, @"<img\s"));
        Assert.DoesNotContain("<video", main);
        Assert.Equal(0, Regex.Count(html, @"(?:src|poster)=""https?:"));
    }

    [Fact]
    public async Task Real_projects_reference_no_third_party_host_except_declared_external_links()
    {
        var factory = _site.RealFactory();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var client = factory.CreateClient();

        foreach (var project in store.Projects)
        {
            var html = await client.GetStringAsync("/projects/" + project.Slug);
            var allowed = project.Links.Select(l => l.Url)
                .Concat(project.Media.Where(m => m.Kind == MediaKind.Youtube).Select(m => m.Src))
                .Concat(TestSite.FooterHrefs)
                .ToHashSet(StringComparer.Ordinal);

            var absolute = Regex.Matches(html, @"\s(?:src|href|poster|data|action|srcset)=""((?:https?:)?//[^""]*)""")
                .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value));
            Assert.All(absolute, u => Assert.True(allowed.Contains(u), $"{project.Slug}: undeclared external reference {u}"));

            // Anything external that is in the media block (not an anchor) is a bug: only a-tags may leave the site.
            var nonAnchor = Regex.Matches(html, @"<(?:img|source|video|script|iframe|embed|object|link|form)\s[^>]*>")
                .Select(m => m.Value)
                .Where(t => Regex.IsMatch(t, @"(?:src|href|poster|action)=""(?:https?:)?//"));
            Assert.Empty(nonAnchor);
            Assert.DoesNotContain("<iframe", html, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Every_real_project_link_is_rendered_once_in_the_link_bar()
    {
        var factory = _site.RealFactory();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var client = factory.CreateClient();

        foreach (var project in store.Projects.Where(p => p.Links.Count > 0))
        {
            var html = await client.GetStringAsync("/projects/" + project.Slug);
            var anchors = TestSite.Anchor().Matches(TestSite.Between(html, "<main", "</main>"))
                .Where(a => a.Groups[1].Value.Contains("ext-link")).ToList();
            Assert.Equal(project.Links.Count, anchors.Count);
        }
    }
}
