using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Portfolio.Tests;

/// <summary>
/// Issue #73: a deployed container cannot throw, so the "exception renders /Error with 500" check lives here.
/// A test-only startup filter adds a path that throws, in the Production environment.
/// </summary>
public sealed class ProductionErrorHandlerTests
{
    private sealed class ThrowingFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            // Runs for any request no endpoint handled, after UseExceptionHandler("/Error") in the pipeline.
            app.Run(_ => throw new InvalidOperationException("test-only failure"));
        };
    }

    [Fact]
    public async Task Thrown_exception_in_Production_renders_the_Error_page_with_500()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Content:Root", Path.Combine(RepoPaths.Root, "content"));
            b.ConfigureServices(s => s.AddTransient<IStartupFilter, ThrowingFilter>());
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/does-not-exist-so-it-throws");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Something went wrong.", body);
        Assert.DoesNotContain("test-only failure", body);
    }
}
