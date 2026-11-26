using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>The home intro banner (design doc, "Home intro banner").</summary>
public sealed class HomeIntroBannerTests : IDisposable
{
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }

    private async Task<string> MainAsync(string path, SiteSettings? site = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            if (site is null)
            {
                return;
            }

            var real = services.BuildServiceProvider().GetRequiredService<IContentStore>();
            services.AddSingleton<IContentStore>(new SwappedSite(real, site));
        }));
        _factories.Add(factory);
        var response = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>");
    }

    private static SiteSettings Site(string? summary) => new()
    {
        Name = "N",
        Tagline = "T",
        Intro = "Lead <b>line</b> & more.",
        Summary = summary,
    };

    [Fact]
    public async Task Real_content_renders_labelled_section_with_intro_then_summary()
    {
        var main = await MainAsync("/");
        var real = _factories[0].Services.GetRequiredService<IContentStore>().Site;
        var section = TestSite.Between(main, "<section", "</section>");

        Assert.Contains("ABOUT", section);
        var labelledBy = TestSite.Attr(Regex.Match(section, @"<section\s([^>]*)>").Groups[1].Value, "aria-labelledby");
        Assert.Matches($@"id=""{Regex.Escape(labelledBy)}""", section);
        var text = WebUtility.HtmlDecode(section);
        var intro = text.IndexOf(real.Intro[..30], StringComparison.Ordinal);
        var summary = text.IndexOf(real.Summary![..30], StringComparison.Ordinal);
        Assert.True(intro > 0 && summary > intro, "intro first, then summary");
        Assert.Single(Regex.Matches(main, @"<h1[\s>]"));
        Assert.DoesNotContain("<a ", section);
        Assert.DoesNotContain("<img", section);
        Assert.DoesNotContain("<button", section);
    }

    [Fact]
    public async Task Banner_sits_before_the_project_list()
    {
        var main = await MainAsync("/");

        Assert.True(main.IndexOf("<section", StringComparison.Ordinal) < main.IndexOf("<article", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Content_is_html_encoded()
    {
        var main = await MainAsync("/", Site("Summary <i>x</i>"));

        Assert.Contains("Lead &lt;b&gt;line&lt;/b&gt; &amp; more.", main);
        Assert.Contains("Summary &lt;i&gt;x&lt;/i&gt;", main);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_summary_omits_the_banner_but_keeps_the_intro_as_plain_text(string? summary)
    {
        var main = await MainAsync("/", Site(summary));

        Assert.DoesNotContain("<section", main);
        Assert.DoesNotContain("ABOUT", main);
        Assert.Contains("Lead &lt;b&gt;line&lt;/b&gt; &amp; more.", main);
    }

    [Fact]
    public async Task Banner_is_not_on_the_cv_page()
    {
        var main = await MainAsync("/cv");

        Assert.DoesNotContain("ABOUT", main);
    }

    private sealed class SwappedSite(IContentStore inner, SiteSettings site) : IContentStore
    {
        public IReadOnlyList<Project> Projects => inner.Projects;

        public CvProfile Cv => inner.Cv;

        public SiteSettings Site => site;

        public Project? GetProject(string slug) => inner.GetProject(slug);
    }
}
