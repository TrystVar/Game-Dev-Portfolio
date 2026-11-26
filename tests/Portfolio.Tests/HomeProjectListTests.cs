using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Tests;

/// <summary>The home page project card grid and mini-project capsules (real content).</summary>
public class HomeProjectListTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<string> MainAsync()
    {
        var response = await factory.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return TestSite.Between(await response.Content.ReadAsStringAsync(), "<main", "</main>");
    }

    private IContentStore Store => factory.Services.GetRequiredService<IContentStore>();

    private static List<string> Articles(string main, string cls) =>
        Regex.Matches(main, $@"<article class=""{cls}"".*?</article>", RegexOptions.Singleline).Select(m => m.Value).ToList();

    private static string Title(string article, string tag) =>
        WebUtility.HtmlDecode(Regex.Replace(Regex.Match(article, $@"<{tag}[^>]*>(.*?)</{tag}>", RegexOptions.Singleline).Groups[1].Value, "<[^>]+>", "").Trim());

    private static List<string> Items(string article, string listClass)
    {
        var list = Regex.Match(article, $@"<ul class=""{listClass}"">(.*?)</ul>", RegexOptions.Singleline);
        return list.Success
            ? Regex.Matches(list.Groups[1].Value, @"<li[^>]*>(.*?)</li>", RegexOptions.Singleline).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Trim())).ToList()
            : [];
    }

    [Fact]
    public void Full_and_mini_lists_are_disjoint_and_together_are_every_visible_project()
    {
        var model = new Portfolio.Web.Pages.IndexModel(Store);
        model.OnGet(null, null);

        Assert.Empty(model.FullProjects.Select(p => p.Slug).Intersect(model.MiniProjects.Select(p => p.Slug)));
        Assert.Equal(
            Store.Projects.Select(p => p.Slug).Order(),
            model.FullProjects.Concat(model.MiniProjects).Select(p => p.Slug).Order());
    }

    [Fact]
    public async Task Grid_has_one_card_per_full_project_in_store_order()
    {
        var full = Store.Projects.Where(p => p.Size == ProjectSize.Full).ToList();
        var main = await MainAsync();

        Assert.NotEmpty(full);
        Assert.Equal(full.Select(p => p.Title), Articles(main, "project-card").Select(a => Title(a, "h2")));
        Assert.Single(Regex.Matches(main, @"<h1[\s>]"));
        Assert.DoesNotContain("Placeholder", main);
    }

    [Fact]
    public async Task Each_card_shows_cover_roles_tags_and_a_single_detail_link()
    {
        var main = await MainAsync();
        var cards = Articles(main, "project-card");

        foreach (var (project, card) in Store.Projects.Where(p => p.Size == ProjectSize.Full).Zip(cards))
        {
            var img = Regex.Match(card, @"<img\s([^>]*)>").Groups[1].Value;
            Assert.Equal(MediaUrl.For(project.Slug, project.Cover!), TestSite.Attr(img, "src"));
            Assert.Equal(project.CoverAlt, WebUtility.HtmlDecode(TestSite.Attr(img, "alt")));
            Assert.Equal("lazy", TestSite.Attr(img, "loading"));
            Assert.Equal("1280", TestSite.Attr(img, "width"));
            Assert.Equal("720", TestSite.Attr(img, "height"));

            Assert.Equal(project.Roles, Items(card, "project-card__roles"));
            Assert.Equal(project.Tags, Items(card, "project-card__tags"));

            var anchor = Assert.Single(TestSite.Anchor().Matches(card));
            Assert.Equal($"/projects/{project.Slug}", TestSite.Attr(anchor.Groups[1].Value, "href"));
            Assert.Equal(project.Title, WebUtility.HtmlDecode(anchor.Groups[2].Value.Trim()));
            Assert.DoesNotContain("_blank", card);
        }
    }

    [Fact]
    public async Task Mini_projects_are_capsules_after_the_grid_with_no_image_and_at_most_three_tags()
    {
        var minis = Store.Projects.Where(p => p.Size == ProjectSize.Mini).ToList();
        var main = await MainAsync();
        var capsules = Articles(main, "project-capsule");

        Assert.NotEmpty(minis);
        Assert.Equal(minis.Select(p => p.Title), capsules.Select(c => Title(c, "h3")));
        Assert.Matches(@"<section class=""project-capsules"" aria-labelledby=""(\w[\w-]*)"">", main);
        Assert.True(main.LastIndexOf("project-card\"", StringComparison.Ordinal) < main.IndexOf("project-capsules", StringComparison.Ordinal));
        foreach (var (project, capsule) in minis.Zip(capsules))
        {
            Assert.DoesNotContain("<img", capsule);
            Assert.Equal(project.Tags.Take(3).ToList(), Items(capsule, "project-capsule__tags"));
            Assert.Equal(project.Roles, Items(capsule, "project-capsule__roles"));
            var anchor = Assert.Single(TestSite.Anchor().Matches(capsule));
            Assert.Equal($"/projects/{project.Slug}", TestSite.Attr(anchor.Groups[1].Value, "href"));
        }

        Assert.Equal(Articles(main, "project-card").Count, Regex.Count(main, @"<img\s"));
    }

    [Fact]
    public async Task Page_has_one_anchor_per_project_and_no_external_links()
    {
        var main = await MainAsync();

        Assert.Equal(Store.Projects.Count, TestSite.Anchor().Matches(main).Count(m => TestSite.Attr(m.Groups[1].Value, "href").StartsWith("/projects/", StringComparison.Ordinal)));
        Assert.DoesNotContain("href=\"http", main);
        Assert.DoesNotContain("target=\"_blank\"", main);
    }
}
