using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

/// <summary>A project's optional <c>url</c>: absolute https only, like every other link.</summary>
public class ProjectExternalUrlTests
{
    private const string Minimal = """
        ---
        title: T
        slug: t
        tagline: One line.
        roles: [programmer]
        team: solo
        engine: e
        context: c
        type: solo
        size: mini
        ---
        """;

    private static string With(string line) => Minimal.Replace("\n---", "\n" + line + "\n---");

    [Fact]
    public void Url_is_null_when_absent()
    {
        var result = ProjectParser.Parse("p/index.md", Minimal);

        Assert.Empty(result.Errors);
        Assert.Null(result.Project!.Url);
    }

    [Fact]
    public void Absolute_https_url_is_read()
    {
        var result = ProjectParser.Parse("p/index.md", With("url: https://trystvar.dev"));

        Assert.Empty(result.Errors);
        Assert.Equal("https://trystvar.dev", result.Project!.Url);
    }

    [Theory]
    [InlineData("http://trystvar.dev")]
    [InlineData("//trystvar.dev")]
    [InlineData("/projects/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("trystvar.dev")]
    [InlineData("\"\"")]
    public void Anything_but_an_absolute_https_url_is_reported_against_the_url_field(string value)
    {
        var result = ProjectParser.Parse("p/index.md", With("url: " + value));

        Assert.Null(result.Project);
        var error = Assert.Single(result.Errors);
        Assert.Equal("p/index.md", error.File);
        Assert.Equal("url", error.Field);
        Assert.Contains("https://", error.Message);
    }
}
