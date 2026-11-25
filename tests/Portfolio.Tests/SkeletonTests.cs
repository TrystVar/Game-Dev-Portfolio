using System.Net;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

public class SkeletonTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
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
