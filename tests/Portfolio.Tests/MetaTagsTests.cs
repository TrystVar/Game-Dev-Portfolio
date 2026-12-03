using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

/// <summary>Per-site meta tags: description, Open Graph, Twitter card, canonical, theme-color and favicon, for both real content roots.</summary>
public sealed class MetaTagsTests : IDisposable
{
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var f in _factories)
        {
            f.Dispose();
        }
    }

    private HttpClient Client(string contentDir)
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Content:Root", Path.Combine(RepoPaths.Root, contentDir)));
        _factories.Add(factory);
        return factory.CreateClient();
    }

    private static async Task<string> Get(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Theory]
    [InlineData("content", "https://trystvar.dev", "#13222b", "og-game.png", "favicon-game.svg")]
    [InlineData("content-swe", "https://code.trystvar.dev", "#f6f7f5", "og-swe.png", "favicon-swe.svg")]
    public async Task Home_emits_the_sites_meta_tags(string dir, string url, string themeColor, string image, string icon)
    {
        using var client = Client(dir);

        var html = await Get(client, "/");

        Assert.Contains("<meta property=\"og:type\" content=\"website\"", html);
        Assert.Contains("<meta property=\"og:site_name\" content=\"Parsa Fadaeikhedmat\"", html);
        Assert.Contains("<meta property=\"og:title\"", html);
        Assert.Contains("<meta property=\"og:description\"", html);
        Assert.Contains($"<meta property=\"og:url\" content=\"{url}/\"", html);
        Assert.Contains($"<link rel=\"canonical\" href=\"{url}/\"", html);
        Assert.Contains($"<meta property=\"og:image\" content=\"{url}/{image}\"", html);
        Assert.Contains("<meta name=\"twitter:card\" content=\"summary_large_image\"", html);
        Assert.Contains($"<meta name=\"theme-color\" content=\"{themeColor}\"", html);
        Assert.Contains($"<link rel=\"icon\" href=\"/{icon}\"", html);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/" + image)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/" + icon)).StatusCode);
    }

    [Fact]
    public async Task Project_page_uses_its_own_title_summary_and_cover()
    {
        using var client = Client("content");
        var slug = Directory.GetDirectories(Path.Combine(RepoPaths.Root, "content", "projects"))
            .Select(Path.GetFileName)
            .First(s => !s!.StartsWith('_') && File.Exists(Path.Combine(RepoPaths.Root, "content", "projects", s, "cover.webp")))!;

        var html = await Get(client, "/projects/" + slug);

        Assert.Contains($"<meta property=\"og:url\" content=\"https://trystvar.dev/projects/{slug}\"", html);
        Assert.Contains($"<link rel=\"canonical\" href=\"https://trystvar.dev/projects/{slug}\"", html);
        Assert.Contains($"<meta property=\"og:image\" content=\"https://trystvar.dev/media/{slug}/cover.webp\"", html);
        Assert.Contains("<meta property=\"og:type\" content=\"article\"", html);
    }

    [Fact]
    public async Task Without_a_url_the_absolute_tags_are_omitted()
    {
        var root = Path.Combine(Path.GetTempPath(), "portfolio-meta-" + Guid.NewGuid().ToString("N"));
        try
        {
            CopyDir(Path.Combine(RepoPaths.Root, "content-swe"), root);
            var site = Path.Combine(root, "site.yml");
            File.WriteAllLines(site, File.ReadAllLines(site).Where(l => !l.StartsWith("url:", StringComparison.Ordinal)));
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", root));
            using var client = factory.CreateClient();

            var html = await Get(client, "/");

            Assert.DoesNotContain("og:url", html);
            Assert.DoesNotContain("og:image", html);
            Assert.DoesNotContain("rel=\"canonical\"", html);
            Assert.Contains("og:title", html);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("ftp://example.com")]
    [InlineData("example.com")]
    [InlineData("/relative")]
    public void Site_url_must_be_an_absolute_http_or_https_url(string url)
    {
        var result = SiteParser.Parse("site.yml", $"name: N\ntagline: T\nintro: I\nurl: {url}\n");

        Assert.Contains(result.Errors, e => e.Field == "url");
    }

    [Fact]
    public void Site_url_is_read_without_a_trailing_slash_and_optional()
    {
        Assert.Null(SiteParser.Parse("site.yml", "name: N\ntagline: T\nintro: I\n").Value!.Url);
        Assert.Equal("https://x.dev", SiteParser.Parse("site.yml", "name: N\ntagline: T\nintro: I\nurl: https://x.dev/\n").Value!.Url);
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.GetDirectories(from))
        {
            CopyDir(dir, Path.Combine(to, Path.GetFileName(dir)));
        }
    }
}
