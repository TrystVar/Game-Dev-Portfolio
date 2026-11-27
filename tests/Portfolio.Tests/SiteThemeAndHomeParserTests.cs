using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Tests;

/// <summary>site.yml <c>theme</c> and <c>home</c>: defaults keep the game site unchanged; bad values name file and field.</summary>
public class SiteThemeAndHomeParserTests
{
    private const string Site = "name: N\ntagline: T\nintro: I\n";

    [Fact]
    public void Defaults_are_dark_and_projects_so_the_game_site_is_unchanged()
    {
        var result = SiteParser.Parse("site.yml", Site);

        Assert.Empty(result.Errors);
        Assert.Equal(SiteTheme.Dark, result.Value!.Theme);
        Assert.Equal(HomeLayout.Projects, result.Value.Home);
        Assert.Null(result.Value.Eyebrow);
    }

    [Fact]
    public void Light_theme_and_cv_home_are_read()
    {
        var result = SiteParser.Parse("site.yml", Site + "theme: light\nhome: cv\neyebrow: \" Somewhere \"\n");

        Assert.Empty(result.Errors);
        Assert.Equal(SiteTheme.Light, result.Value!.Theme);
        Assert.Equal(HomeLayout.Cv, result.Value.Home);
        Assert.Equal("Somewhere", result.Value.Eyebrow);
    }

    [Theory]
    [InlineData("theme: LIGHT", SiteTheme.Light)]
    [InlineData("theme: dark", SiteTheme.Dark)]
    public void Theme_is_case_insensitive(string line, SiteTheme expected) =>
        Assert.Equal(expected, SiteParser.Parse("site.yml", Site + line).Value!.Theme);

    [Theory]
    [InlineData("theme", "sepia")]
    [InlineData("theme", "\"\"")]
    [InlineData("home", "grid")]
    [InlineData("home", "\"\"")]
    public void Invalid_value_is_reported_against_file_and_field(string field, string value)
    {
        var result = SiteParser.Parse("site.yml", Site + $"{field}: {value}\n");

        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal("site.yml", error.File);
        Assert.Equal(field, error.Field);
    }

    [Fact]
    public void Invalid_theme_message_lists_the_allowed_values()
    {
        var error = Assert.Single(SiteParser.Parse("site.yml", Site + "theme: sepia\n").Errors);

        Assert.Contains("dark, light", error.Message);
    }
}
