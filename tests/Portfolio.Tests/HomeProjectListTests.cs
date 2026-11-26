using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>The Stage 2 plain-text project list on the home page.</summary>
public class HomeProjectListTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<string> MainAsync()
    {
        var response = await factory.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>");
    }

    [Fact]
    public async Task Lists_every_visible_project_title_in_store_order_without_detail_links()
    {
        var store = factory.Services.GetRequiredService<IContentStore>();
        var main = await MainAsync();
        var text = WebUtility.HtmlDecode(main);

        Assert.NotEmpty(store.Projects);
        var headings = Regex.Matches(main, @"<h2[^>]*>(.*?)</h2>", RegexOptions.Singleline)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value).Trim())
            .ToList();
        Assert.Equal(store.Projects.Select(p => p.Title), headings);
        Assert.DoesNotContain("/projects/", main);
        Assert.DoesNotContain("Placeholder", main);
        Assert.Single(Regex.Matches(main, @"<h1[\s>]"));
    }

    [Fact]
    public async Task Shows_roles_and_every_link_with_safe_external_attributes()
    {
        var store = factory.Services.GetRequiredService<IContentStore>();
        var main = await MainAsync();
        var text = WebUtility.HtmlDecode(main);
        var anchors = TestSite.Anchor().Matches(main);

        foreach (var project in store.Projects)
        {
            foreach (var role in project.Roles)
            {
                Assert.Contains(role, text);
            }
        }

        var links = store.Projects.SelectMany(p => p.Links).ToList();
        Assert.Equal(links.Count, anchors.Count);
        foreach (var link in links)
        {
            var match = anchors.Single(a => WebUtility.HtmlDecode(TestSite.Attr(a.Groups[1].Value, "href")) == link.Url && WebUtility.HtmlDecode(a.Groups[2].Value).Contains(link.Label));
            Assert.Equal("_blank", TestSite.Attr(match.Groups[1].Value, "target"));
            Assert.Equal("noopener noreferrer", TestSite.Attr(match.Groups[1].Value, "rel"));

            // Screen readers are told the link opens a new tab; the visible label stays the anchor text.
            const string hidden = "<span class=\"visually-hidden\"> (opens in a new tab)</span>";
            var inner = match.Groups[2].Value;
            Assert.EndsWith(hidden, inner);
            Assert.Equal(link.Label, WebUtility.HtmlDecode(inner[..^hidden.Length]));
        }
    }
}
