using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

public class LinkUrlValidationTests
{
    private static string Doc(string url) =>
        $"---\ntitle: T\nslug: t\ntagline: x\nroles: [dev]\nteam: solo\nengine: Godot\ncontext: c\ntype: solo\ncover: c.webp\ncoverAlt: a\nlinks:\n  - {{label: a, url: \"https://ok.test\", kind: itch}}\n  - {{label: b, url: \"{url}\", kind: itch}}\n---\n";

    [Theory]
    [InlineData("http://x.test")]
    [InlineData("ftp://x.test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("//x.test")]
    [InlineData("x.test")]
    [InlineData("https://")]
    public void Non_https_link_url_is_an_error_naming_the_field(string url)
    {
        var result = ProjectParser.Parse("f.md", Doc(url));

        var error = Assert.Single(result.Errors);
        Assert.Equal("links[1].url", error.Field);
        Assert.Equal("f.md", error.File);
        Assert.Contains("https", error.Message);
    }

    [Fact]
    public void Https_link_url_is_accepted() =>
        Assert.Empty(ProjectParser.Parse("f.md", Doc("HTTPS://x.test/a?b=1")).Errors);

    [Fact]
    public void Non_https_site_social_url_is_an_error()
    {
        var result = SiteParser.Parse("site.yml",
            "name: N\ntagline: T\nintro: I\nsocial:\n  - {label: a, url: \"http://x.test\", kind: github}\n");

        var error = Assert.Single(result.Errors);
        Assert.Equal("social[0].url", error.Field);
    }
}
