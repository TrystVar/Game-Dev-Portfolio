using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #72: /healthz answers 200 "ok" as plain text, uncached, once content has loaded.</summary>
public sealed class HealthzTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-healthz-" + Guid.NewGuid().ToString("N"));

    public HealthzTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Healthz_returns_200_ok_plain_text_with_no_caching()
    {
        using var client = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Content:Root", _root)).CreateClient();

        var response = await client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("content")]
    [InlineData("content-swe")]
    public async Task Healthz_is_ok_for_the_real_game_and_swe_content_roots(string folder)
    {
        using var client = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Content:Root", Path.Combine(RepoPaths.Root, folder))).CreateClient();

        var response = await client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync());
    }
}
