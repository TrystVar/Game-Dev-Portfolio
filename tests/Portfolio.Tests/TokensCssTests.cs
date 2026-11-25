using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

public class TokensCssTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Tokens_css_is_served_as_css()
    {
        var response = await factory.CreateClient().GetAsync("/css/tokens.css");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("--night", "#171a24")]
    [InlineData("--night-2", "#1d2030")]
    [InlineData("--dusk", "#4f485e")]
    [InlineData("--moss", "#6f8b6c")]
    [InlineData("--bone", "#bebc99")]
    [InlineData("--mist", "#95919e")]
    [InlineData("--accent", "#9bbc0f")]
    public async Task Tokens_css_defines_palette_token(string name, string hex)
    {
        var css = await GetTokensAsync();

        Assert.Matches(new Regex($@"{Regex.Escape(name)}\s*:\s*{hex}\s*;", RegexOptions.IgnoreCase), css);
    }

    [Fact]
    public async Task Tokens_css_defines_dark_default_and_both_light_blocks()
    {
        var css = await GetTokensAsync();

        Assert.Contains(":root {", css);
        Assert.Contains(":root[data-theme=\"light\"]", css);
        Assert.Contains("@media (prefers-color-scheme: light)", css);
        Assert.Contains(":root:not([data-theme=\"dark\"])", css);
    }

    [Fact]
    public async Task Home_page_links_tokens_css()
    {
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Matches(@"<link[^>]+rel=""stylesheet""[^>]+href=""/css/tokens(\.[A-Za-z0-9]+)?\.css""", html);
    }

    private async Task<string> GetTokensAsync() =>
        await factory.CreateClient().GetStringAsync("/css/tokens.css");
}
