using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>
/// Issue #28 gap fillers on a controlled content set: 200 and 404 for project detail URLs (full, mini, draft),
/// rendered card details under a filter, ordering, the capsule tag cap and URL-safe cover paths.
/// </summary>
public sealed class PagesFixture : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-pages-" + Guid.NewGuid().ToString("N"));

    public PagesFixture()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");

        // Loader order is featured, then order, then title: expect zeta (featured), beta (order 1), alpha (order 2), then the mini.
        Add("alpha", "full", "team", "Programmer", order: 2, tags: "[a, b, c, d, e]");
        Add("beta", "full", "solo", "Composer", order: 1, tags: "[bx, by]");
        Add("zeta", "full", "solo", "Programmer", order: 9, featured: true, tags: "[zx]");
        Add("mini-one", "mini", "team", "Programmer", order: 1, tags: "[t1, t2, t3, t4, t5]");
        Add("gone", "full", "solo", "Programmer", draft: true, title: "DRAFT-TITLE", tagline: "DRAFT-TAGLINE", body: "DRAFT-SECRET");

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
    }

    public WebApplicationFactory<Program> Factory { get; }

    public void Dispose()
    {
        Factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private void Add(string slug, string size, string type, string role, int order = 0, bool featured = false, bool draft = false, string tags = "[]", string? title = null, string tagline = "t", string body = "Body")
    {
        var dir = Path.Combine(_root, "projects", slug);
        Directory.CreateDirectory(dir);
        var cover = size == "full" ? $"cover: cover.png\ncoverAlt: Alt for {slug}\n" : "";
        File.WriteAllText(
            Path.Combine(dir, "index.md"),
            $"---\ntitle: {title ?? slug}\nslug: {slug}\ntagline: {tagline}\nroles: [{role}]\ntags: {tags}\nteam: solo\nengine: e\ncontext: c\ntype: {type}\nsize: {size}\norder: {order}\nfeatured: {(featured ? "true" : "false")}\n{cover}draft: {(draft ? "true" : "false")}\n---\n{body}\n");
        if (size == "full")
        {
            File.WriteAllBytes(Path.Combine(dir, "cover.png"), [0x89, 0x50, 0x4E, 0x47, 1]);
        }
    }
}

public class ProjectPagesIntegrationTests(PagesFixture fixture) : IClassFixture<PagesFixture>
{
    private HttpClient Client => fixture.Factory.CreateClient();

    private async Task<string> MainAsync(string path)
    {
        var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.WithoutHidden(TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>"));
    }

    [Theory]
    [InlineData("/projects/alpha")]
    [InlineData("/projects/alpha/")]
    [InlineData("/projects/mini-one")]
    [InlineData("/projects/mini-one/")]
    public async Task Published_full_and_mini_projects_return_200_html(string path)
    {
        var response = await Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Draft_detail_returns_404_and_never_leaks_the_draft()
    {
        var response = await Client.GetAsync("/projects/gone");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("DRAFT-SECRET", body);
        Assert.DoesNotContain("DRAFT-TITLE", body);
        Assert.DoesNotContain("DRAFT-TAGLINE", body);
    }

    [Fact]
    public async Task Draft_is_absent_from_the_home_page_and_its_media_is_not_served()
    {
        var main = await MainAsync("/");

        Assert.DoesNotContain("/projects/gone", main);
        Assert.DoesNotContain("DRAFT-TITLE", main);
        Assert.DoesNotContain("DRAFT-TAGLINE", main);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/media/gone/cover.png")).StatusCode);
    }

    [Fact]
    public async Task Cards_follow_featured_then_order_then_title_and_capsules_come_after()
    {
        var main = await MainAsync("/");
        var slugs = Regex.Matches(main, @"href=""/projects/([^""]+)""").Select(m => m.Groups[1].Value).ToArray();

        Assert.Equal(["zeta", "beta", "alpha", "mini-one"], slugs);
    }

    [Fact]
    public async Task Filtered_cards_keep_cover_alt_title_and_detail_link()
    {
        var main = await MainAsync("/?role=programming&type=team");
        var card = Assert.Single(Regex.Matches(main, @"<article class=""project-card"".*?</article>", RegexOptions.Singleline));

        var img = Regex.Match(card.Value, @"<img\s([^>]*)>").Groups[1].Value;
        Assert.Equal("/media/alpha/cover.png", TestSite.Attr(img, "src"));
        Assert.Equal("Alt for alpha", TestSite.Attr(img, "alt"));
        Assert.Contains("href=\"/projects/alpha\"", card.Value);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/media/alpha/cover.png")).StatusCode);
    }

    [Fact]
    public async Task Card_shows_every_tag_while_the_capsule_caps_at_the_first_three_in_order()
    {
        var main = await MainAsync("/");
        var card = main.Split("<article", StringSplitOptions.RemoveEmptyEntries).Single(chunk => chunk.Contains("href=\"/projects/alpha\"", StringComparison.Ordinal));
        var capsule = Regex.Match(main, @"<article class=""project-capsule"".*?</article>", RegexOptions.Singleline).Value;

        Assert.Equal(["a", "b", "c", "d", "e"], Regex.Matches(card, @"<li class=""tag"">([^<]*)</li>").Select(m => m.Groups[1].Value));
        Assert.Equal(["t1", "t2", "t3"], Regex.Matches(capsule, @"<li class=""tag"">([^<]*)</li>").Select(m => m.Groups[1].Value));
        Assert.DoesNotContain("<img", capsule);
    }

    [Fact]
    public async Task Filtered_page_with_no_match_still_returns_200_and_no_cards()
    {
        var main = await MainAsync("/?role=management");

        Assert.DoesNotContain("project-card", main);
        Assert.DoesNotContain("project-capsule", main);
    }
}

/// <summary>Media file and slug names with URL-special characters must still produce working card and detail page URLs.</summary>
public class CardCoverUrlTests
{
    [Theory]
    [InlineData("a#b c.png", "/media/odd/a%23b%20c.png")]
    [InlineData("what?.png", "/media/odd/what%3F.png")]
    [InlineData("100%.png", "/media/odd/100%25.png")]
    [InlineData("\u00e9.png", "/media/odd/%C3%A9.png")]
    public async Task Cover_name_with_special_characters_is_url_encoded_in_the_card_src(string cover, string expectedSrc)
    {
        using var site = new OddSite(cover);

        var html = await site.Client.GetStringAsync("/");
        var src = TestSite.Attr(Regex.Match(html, @"<img\s([^>]*)>").Groups[1].Value, "src");

        Assert.Equal(expectedSrc, src);
        Assert.Equal(HttpStatusCode.OK, (await site.Client.GetAsync(src)).StatusCode);
    }

    [Fact]
    public async Task Detail_page_media_with_hash_or_question_mark_is_url_encoded_and_served()
    {
        using var site = new OddSite("a#b c.png", mediaSrc: "sub dir/what?.png");

        var html = await site.Client.GetStringAsync("/projects/odd");
        var srcs = Regex.Matches(html, @"<img\s([^>]*)>").Select(m => TestSite.Attr(m.Groups[1].Value, "src")).Where(x => x.StartsWith("/media/", StringComparison.Ordinal)).ToList();

        Assert.Equal(["/media/odd/a%23b%20c.png", "/media/odd/sub%20dir/what%3F.png"], srcs);
        foreach (var src in srcs)
        {
            Assert.Equal(HttpStatusCode.OK, (await site.Client.GetAsync(src)).StatusCode);
        }
    }

    [Fact]
    public async Task Slug_with_special_characters_gets_an_encoded_card_link_that_resolves()
    {
        using var site = new OddSite("c.png", slug: "odd#1 x");

        var html = await site.Client.GetStringAsync("/");
        var href = TestSite.Attr(Regex.Match(html, @"<a class=""project-card__link""([^>]*)>").Groups[1].Value, "href");

        Assert.Equal("/projects/odd%231%20x", href);
        Assert.Equal(HttpStatusCode.OK, (await site.Client.GetAsync(href)).StatusCode);
    }

    private sealed class OddSite : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-odd-" + Guid.NewGuid().ToString("N"));
        private readonly WebApplicationFactory<Program> _factory;

        public OddSite(string cover, string? mediaSrc = null, string slug = "odd")
        {
            var dir = Path.Combine(_root, "projects", slug);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
            File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
            var media = mediaSrc is null ? "" : $"media:\n  - kind: image\n    src: \"{mediaSrc}\"\n    alt: y\n";
            File.WriteAllText(
                Path.Combine(dir, "index.md"),
                $"---\ntitle: odd\nslug: \"{slug}\"\ntagline: t\nroles: [Programmer]\nteam: solo\nengine: e\ncontext: c\ntype: solo\ncover: \"{cover}\"\ncoverAlt: x\n{media}---\nBody\n");
            WritePng(Path.Combine(dir, cover));
            if (mediaSrc is not null)
            {
                WritePng(Path.Combine(dir, mediaSrc));
            }

            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
            Client = _factory.CreateClient();
        }

        public HttpClient Client { get; }

        public void Dispose()
        {
            _factory.Dispose();
            Directory.Delete(_root, recursive: true);
        }

        private static void WritePng(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47, 1]);
        }
    }
}
