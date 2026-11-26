using Microsoft.AspNetCore.Mvc.Testing;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>The real host refuses to start on bad content and names file and field.</summary>
public sealed class StartupRefusalTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-refuse-" + Guid.NewGuid().ToString("N"));

    public StartupRefusalTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects", "alpha"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
        File.WriteAllText(Path.Combine(_root, "projects", "alpha", "index.md"),
            "---\ntitle: A\nslug: alpha\ntagline: t\nroles: [programmer]\nteam: 4\nengine: e\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\n---\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Host_does_not_start_and_the_message_names_file_and_fields()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        var inner = Flatten(ex).OfType<ContentValidationException>().Single();
        Assert.Contains("index.md: field 'team'", inner.Message);
        Assert.Contains("index.md: field 'cover'", inner.Message);
    }

    private static IEnumerable<Exception> Flatten(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            yield return e;
            if (e.InnerException is null)
            {
                yield break;
            }
        }
    }

    [Fact]
    public async Task Host_starts_and_serves_media_once_the_content_is_valid()
    {
        File.WriteAllText(Path.Combine(_root, "projects", "alpha", "index.md"),
            "---\ntitle: A\nslug: alpha\ntagline: t\nroles: [programmer]\nteam: solo\nengine: e\ncontext: c\ntype: solo\ncover: cover.webp\ncoverAlt: a\n---\n");
        File.WriteAllText(Path.Combine(_root, "projects", "alpha", "cover.webp"), "x");
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));
        using var client = factory.CreateClient();

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync("/media/alpha/cover.webp")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public void Host_refuses_to_start_when_site_yml_is_missing_from_a_configured_content_root()
    {
        File.Delete(Path.Combine(_root, "site.yml"));
        File.WriteAllText(Path.Combine(_root, "projects", "alpha", "index.md"), "---\ndraft: true\n---\n");
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root));

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("site.yml", Flatten(ex).OfType<ContentValidationException>().Single().Message);
    }
}
