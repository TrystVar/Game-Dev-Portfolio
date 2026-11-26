using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #38: every page starts with a skip link whose target exists.</summary>
public class SkipLinkTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [MemberData(nameof(TestSite.AllPages), MemberType = typeof(TestSite))]
    public async Task Skip_link_is_the_first_focusable_element_and_targets_main(string path)
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var afterBody = html[html.IndexOf("<body", StringComparison.Ordinal)..];
        var firstFocusable = Regex.Match(afterBody, @"<(a|button|input)[\s>]");
        Assert.Equal("a", firstFocusable.Groups[1].Value);

        var skip = TestSite.Anchor().Match(afterBody);
        Assert.Equal(firstFocusable.Index, skip.Index);
        Assert.Equal("#main", TestSite.Attr(skip.Groups[1].Value, "href"));
        Assert.Contains("skip-link", TestSite.Attr(skip.Groups[1].Value, "class").Split(' '));
        Assert.Equal("Skip to main content", skip.Groups[2].Value.Trim());
        Assert.Contains("<main id=\"main\"", html);
    }
}
