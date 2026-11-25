using System.Net;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

public class SkeletonTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Home_is_served_as_html()
    {
        var response = await factory.CreateClient().GetAsync("/");

        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Home_body_contains_the_page_heading()
    {
        var body = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("<h1>Portfolio</h1>", body);
    }

    [Fact]
    public async Task Head_home_returns_200()
    {
        var request = new HttpRequestMessage(HttpMethod.Head, "/");

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Post_home_is_not_accepted_as_success()
    {
        var response = await factory.CreateClient().PostAsync("/", new StringContent(""));

        Assert.False(response.IsSuccessStatusCode, $"POST / returned {(int)response.StatusCode}");
    }

    [Theory]
    [InlineData("/Index/extra")]
    [InlineData("/Privacy")]
    [InlineData("/%2e%2e/appsettings.json")]
    public async Task Unmapped_paths_return_404(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Error_page_renders()
    {
        var response = await factory.CreateClient().GetAsync("/Error");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public void Web_project_targets_net10()
    {
        var attr = typeof(Program).Assembly
            .GetCustomAttributes(typeof(TargetFrameworkAttribute), false)
            .Cast<TargetFrameworkAttribute>()
            .Single();

        Assert.Equal(".NETCoreApp,Version=v10.0", attr.FrameworkName);
    }

    [Fact]
    public void Solution_references_both_projects()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Portfolio.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var sln = File.ReadAllText(Path.Combine(dir.FullName, "Portfolio.sln"));
        Assert.Contains(@"src\Portfolio.Web\Portfolio.Web.csproj", sln);
        Assert.Contains(@"tests\Portfolio.Tests\Portfolio.Tests.csproj", sln);
    }
}
