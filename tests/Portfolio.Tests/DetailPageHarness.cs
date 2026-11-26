using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>
/// Shared setup for the project detail page tests: serves given projects through a stub store
/// (or the real content), and disposes every factory it created.
/// </summary>
internal sealed class DetailPageHarness : IDisposable
{
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }

    public static Project Make(string slug = "demo", string body = "", string team = "4", string title = "Demo Game") => new()
    {
        Title = title,
        Slug = slug,
        Tagline = "A tagline",
        Roles = ["Design", "Programming"],
        Team = team,
        Engine = "Unity",
        Context = "Course",
        Type = ProjectType.Team,
        Body = body,
        Year = 2025,
        Tags = ["puzzle", "2d"],
        Highlights = ["Shipped in a week"],
    };

    public static int H1Count(string html) => Regex.Count(html, @"<h1[\s>]");

    /// <summary>A client over the real content.</summary>
    public WebApplicationFactory<Program> RealFactory()
    {
        var factory = new WebApplicationFactory<Program>();
        _factories.Add(factory);
        return factory;
    }

    /// <summary>A client whose store serves only the given projects.</summary>
    public HttpClient ClientWith(params Project[] projects)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            var real = services.BuildServiceProvider().GetRequiredService<IContentStore>();
            services.AddSingleton<IContentStore>(new StubStore(real, projects));
        }));
        _factories.Add(factory);
        return factory.CreateClient();
    }

    /// <summary>Fetches the project's page (expecting 200) and returns the full html and the main element.</summary>
    public async Task<(string Html, string Main)> PageAsync(Project project)
    {
        var response = await ClientWith(project).GetAsync("/projects/" + project.Slug);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        return (html, TestSite.Between(html, "<main", "</main>"));
    }

    private sealed class StubStore(IContentStore inner, params Project[] projects) : IContentStore
    {
        public IReadOnlyList<Project> Projects => projects;

        public CvProfile Cv => inner.Cv;

        public SiteSettings Site => inner.Site;

        public Project? GetProject(string slug) => projects.FirstOrDefault(p => p.Slug == slug);
    }
}
