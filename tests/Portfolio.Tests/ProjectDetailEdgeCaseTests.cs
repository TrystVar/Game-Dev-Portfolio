using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Rendering;
using Portfolio.Web.Content.Repository;
using static Portfolio.Tests.DetailPageHarness;

namespace Portfolio.Tests;

/// <summary>Issue #27 sub-task B: failure and edge cases for the detail page (complements ProjectDetailPageTests).</summary>
public sealed class ProjectDetailEdgeCaseTests : IDisposable
{
    private readonly DetailPageHarness _site = new();

    public void Dispose() => _site.Dispose();

    private Task<(string Html, string Main)> PageAsync(Project project) => _site.PageAsync(project);

    // ---- team ----

    [Fact]
    public async Task Team_of_one_reads_1_person_not_1_people()
    {
        var (_, main) = await PageAsync(Make(team: "1"));

        Assert.Contains("1 person", main);
        Assert.DoesNotContain("1 people", main);
    }

    [Theory]
    [InlineData("2", "2 people")]
    [InlineData("10", "10 people")]
    [InlineData("Solo", "Solo")]
    [InlineData("SOLO", "Solo")]
    [InlineData("a handful", "a handful")]
    public async Task Team_value_formats(string team, string expected)
    {
        var (_, main) = await PageAsync(Make(team: team));

        Assert.Matches($@"<dt>Team</dt><dd>{Regex.Escape(expected)}</dd>", main);
    }

    [Fact]
    public async Task Blank_team_omits_the_team_fact()
    {
        var (_, main) = await PageAsync(Make(team: "  "));

        Assert.DoesNotContain("<dt>Team</dt>", main);
    }

    // ---- body variants ----

    [Fact]
    public async Task Body_with_only_What_I_learned_shows_that_section_and_no_empty_prose()
    {
        var (_, main) = await PageAsync(Make(body: "## What I learned\n\nScoping.\n"));

        Assert.Contains("Scoping.", main);
        Assert.Matches(@"<h2[^>]*>\s*What I learned\s*</h2>", main);
        // exactly one prose block (the learned one); no empty write-up div
        Assert.Single(Regex.Matches(main, @"class=""prose"""));
        Assert.DoesNotMatch(@"<div class=""prose"">\s*</div>", main);
    }

    [Fact]
    public async Task Learned_heading_with_no_content_omits_the_section()
    {
        var (_, main) = await PageAsync(Make(body: "Intro text.\n\n## What I learned\n"));

        Assert.Contains("Intro text.", main);
        Assert.DoesNotContain("What I learned", main);
        Assert.DoesNotMatch(@"<div class=""prose"">\s*</div>", main);
    }

    [Fact]
    public async Task Body_with_no_headings_renders_paragraphs()
    {
        var (_, main) = await PageAsync(Make(body: "One.\n\nTwo."));

        Assert.Contains("<p>One.</p>", main);
        Assert.Contains("<p>Two.</p>", main);
    }

    [Fact]
    public async Task Body_with_script_iframe_style_and_event_handlers_is_inert()
    {
        var body = "<script>alert(1)</script>\n\n<iframe src=\"https://evil.example\"></iframe>\n\n<style>body{}</style>\n\n"
            + "<a href=\"https://x.example\" onclick=\"x()\">raw</a>\n\n[x](JaVaScRiPt:alert(1))\n\n![i](data:text/html;base64,AAAA)\n\n<div onmouseover=\"x()\">d</div>";
        var (html, main) = await PageAsync(Make(body: body));

        foreach (var banned in new[] { "<script", "<iframe", "<style", "javascript:", "<img", "data:text" })
        {
            Assert.DoesNotContain(banned, main, StringComparison.OrdinalIgnoreCase);
        }

        // Escaped text such as &quot;onclick=&quot; is fine; a live attribute on a tag is not.
        Assert.DoesNotMatch(@"<[^>]*\son\w+\s*=", main);

        Assert.DoesNotMatch(@"<[^>]*evil\.example", html);
    }

    [Fact]
    public async Task Body_h1_does_not_add_a_second_h1()
    {
        // Input: body "# Heading\n\nText". Expected: still exactly one h1 on the page.
        var (html, main) = await PageAsync(Make(body: "# Heading\n\nText"));

        Assert.Equal(1, H1Count(main));
        Assert.Equal(1, H1Count(html));
        Assert.Contains("Heading", main);
    }

    [Fact]
    public async Task Body_h1_inside_learned_section_also_keeps_one_h1()
    {
        var (_, main) = await PageAsync(Make(body: "## What I learned\n\n# Big\n\ntext"));

        Assert.Equal(1, H1Count(main));
    }

    [Fact]
    public async Task Learned_section_headings_are_demoted_one_level_while_write_up_headings_stay()
    {
        var body = "## Setup\n\nWrite-up.\n\n## What I learned\n\n# Planning\n\ntext\n\n### Sub\n\n##### Deep\n\nmore\n\n###### Deepest\n";
        var (_, main) = await PageAsync(Make(body: body));

        Assert.Matches(@"<h2[^>]*>\s*Setup\s*</h2>", main);
        Assert.Matches(@"<h3[^>]*>\s*Planning\s*</h3>", main);
        Assert.Matches(@"<h4[^>]*>\s*Sub\s*</h4>", main);
        Assert.Matches(@"<h6[^>]*>\s*Deep\s*</h6>", main);
        Assert.Matches(@"<h6[^>]*>\s*Deepest\s*</h6>", main);
        Assert.DoesNotMatch(@"<h7", main);
    }

    [Theory]
    [InlineData(ProjectType.Solo, "Solo")]
    [InlineData(ProjectType.Team, "Team")]
    [InlineData(ProjectType.Mod, "Mod")]
    [InlineData(ProjectType.Thesis, "Thesis")]
    public async Task Type_fact_shows_the_label_for_each_project_type(ProjectType type, string label)
    {
        var (_, main) = await PageAsync(Make() with { Type = type });

        Assert.Contains($"<dt>Type</dt><dd>{label}</dd>", main);
    }

    [Theory]
    [InlineData("# A", 0, "<h2")]
    [InlineData("## A", 1, "<h3")]
    [InlineData("###### A", 1, "<h6")]
    [InlineData("##### A", 3, "<h6")]
    [InlineData("# A", 1, "<h3")]
    public void Renderer_clamps_headings_to_h2_through_h6_after_demotion(string markdown, int demote, string expectedTag)
    {
        var html = MarkdownRenderer.Render(markdown, demote);

        Assert.StartsWith(expectedTag, html);
        Assert.DoesNotMatch(@"<h[17]", html);
    }

    [Fact]
    public void Renderer_demotes_or_removes_h1_so_body_cannot_add_one()
    {
        var html = MarkdownRenderer.Render("# Heading\n\nSetext\n======\n");

        Assert.DoesNotMatch(@"<h1[\s>]", html);
    }

    // ---- missing facts ----

    [Theory]
    [InlineData("tagline")]
    [InlineData("engine")]
    [InlineData("context")]
    [InlineData("year")]
    public async Task Each_missing_fact_is_omitted_on_its_own(string missing)
    {
        var p = missing switch
        {
            "tagline" => Make() with { Tagline = "" },
            "engine" => Make() with { Engine = "" },
            "context" => Make() with { Context = "" },
            _ => Make() with { Year = null },
        };
        var (_, main) = await PageAsync(p);

        Assert.DoesNotContain("null", main, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, H1Count(main));
        if (missing == "tagline")
        {
            Assert.DoesNotContain("project-detail__tagline", main);
        }
        else
        {
            Assert.DoesNotContain($">{char.ToUpperInvariant(missing[0])}{missing[1..]}</dt>", main);
        }

        // no empty dd
        Assert.DoesNotMatch(@"<dd>\s*</dd>", main);
    }

    [Fact]
    public async Task Whitespace_only_tagline_renders_no_tagline_paragraph()
    {
        var (_, main) = await PageAsync(Make() with { Tagline = "   " });

        Assert.DoesNotContain("project-detail__tagline", main);
    }

    [Fact]
    public async Task No_highlights_and_no_tags_omit_their_lists_and_headings()
    {
        var (_, main) = await PageAsync(Make() with { Highlights = [], Tags = [] });

        Assert.DoesNotContain("Highlights", main);
        Assert.DoesNotContain("project-detail__tags", main);
        Assert.DoesNotContain("<ul", main);
    }

    // ---- escaping ----

    [Fact]
    public async Task Title_tagline_tags_roles_engine_context_highlights_are_html_escaped()
    {
        var p = Make() with
        {
            Title = "T <script>x</script> & \"q\"",
            Tagline = "<b>tag</b> & \"q\"",
            Tags = ["<i>t</i>", "a&b"],
            Roles = ["<u>r</u>", "\"R\""],
            Engine = "<e>",
            Context = "<c>&",
            Highlights = ["<h>&\""],
        };
        var (html, main) = await PageAsync(p);

        Assert.DoesNotContain("<script>x", html);
        foreach (var raw in new[] { "<b>tag", "<i>t</i>", "<u>r</u>", "<e>", "<c>", "<h>" })
        {
            Assert.DoesNotContain(raw, main);
        }

        Assert.Contains("&lt;i&gt;t&lt;/i&gt;", main);
        Assert.Contains("a&amp;b", main);
        Assert.Contains("&lt;u&gt;r&lt;/u&gt;", main);
        Assert.Contains("&lt;c&gt;&amp;", main);
        Assert.Contains("<title>T &lt;script&gt;x&lt;/script&gt; &amp; &quot;q&quot; - ", html);
    }

    // ---- mini and media ----

    [Fact]
    public async Task Mini_project_with_cover_and_media_still_renders_no_img_or_video()
    {
        var mini = Make() with
        {
            Size = ProjectSize.Mini,
            Cover = "cover.webp",
            CoverAlt = "alt",
            Media = [new ProjectMedia { Src = "a.mp4", Kind = MediaKind.Video, Alt = "v" }, new ProjectMedia { Src = "b.webp", Kind = MediaKind.Image, Alt = "i" }],
        };
        var (html, main) = await PageAsync(mini);

        Assert.DoesNotContain("<img", main);
        Assert.DoesNotContain("<video", main);
        Assert.DoesNotContain("cover.webp", html);
    }

    // ---- page-wide hygiene ----

    [Fact]
    public async Task Page_has_no_inline_script_or_style_and_no_third_party_urls_other_than_footer_and_prose_links()
    {
        var body = "See [the write-up](https://example.com/post).";
        var (html, _) = await PageAsync(Make(body: body));

        Assert.DoesNotMatch(@"<script(?![^>]*\ssrc=)[^>]*>", html);
        Assert.DoesNotMatch(@"<style[\s>]", html);
        Assert.DoesNotMatch(@"\sstyle=""", html);

        // Nothing is fetched from a third party: only <a href> may point off-site.
        var subresources = Regex.Matches(html, @"<(?:script|link|img|video|source|iframe)\s[^>]*(?:src|href)=""(https?:)?//[^""]+""");
        Assert.Empty(subresources);
    }

    [Fact]
    public async Task Detail_page_uses_the_same_layout_landmarks_as_other_pages()
    {
        var (html, _) = await PageAsync(Make());

        Assert.Contains("<main", html);
        Assert.Contains("<footer", html);
        Assert.Matches(@"<html[^>]*\slang=""", html);
    }

    // ---- HEAD ----

    [Fact]
    public async Task Head_request_on_a_project_does_not_error()
    {
        var factory = _site.RealFactory();
        var store = factory.Services.GetRequiredService<IContentStore>();
        var client = factory.CreateClient();

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/projects/" + store.Projects[0].Slug));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Head_request_on_unknown_slug_is_404()
    {
        var response = await _site.RealFactory().CreateClient().SendAsync(new HttpRequestMessage(HttpMethod.Head, "/projects/nope"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

public class MarkdownRendererExternalLinkEdgeCaseTests
{
    [Fact]
    public void External_link_markup_is_exact_and_hidden_text_is_inside_the_anchor()
    {
        var html = MarkdownRenderer.Render("[Post](https://example.com/a)");

        Assert.Matches(@"<a [^>]*href=""https://example\.com/a""[^>]*>Post<span class=""visually-hidden""> \(opens in a new tab\)</span></a>", html);
        Assert.Single(Regex.Matches(html, "target=\"_blank\""));
    }

    [Fact]
    public void Uppercase_scheme_is_still_external()
    {
        var html = MarkdownRenderer.Render("[x](HTTPS://example.com/a)");

        Assert.Contains("target=\"_blank\"", html);
        Assert.Contains("opens in a new tab", html);
    }

    [Fact]
    public void Each_external_link_gets_its_own_hidden_text_and_internal_links_none()
    {
        var html = MarkdownRenderer.Render("[a](https://a.example) and [b](https://b.example) and [c](/local)");

        Assert.Equal(2, Regex.Count(html, "opens in a new tab"));
        Assert.Equal(2, Regex.Count(html, "target=\"_blank\""));
    }

    [Fact]
    public void Image_with_external_src_is_not_turned_into_a_new_tab_link()
    {
        var html = MarkdownRenderer.Render("![alt](https://example.com/i.png)");

        Assert.DoesNotContain("opens in a new tab", html);
        Assert.DoesNotContain("_blank", html);
    }

    [Fact]
    public void Autolink_to_https_opens_in_a_new_tab_safely()
    {
        var html = MarkdownRenderer.Render("<https://example.com/auto>");

        Assert.Contains("rel=\"noopener noreferrer\"", html);
        Assert.Contains("opens in a new tab", html);
    }

    [Fact]
    public void Emphasised_link_text_keeps_markup_and_hidden_text()
    {
        var html = MarkdownRenderer.Render("[**bold**](https://example.com)");

        Assert.Contains("<strong>bold</strong><span class=\"visually-hidden\"> (opens in a new tab)</span>", html);
    }

    [Theory]
    [InlineData("[x](//evil.example/a)")]
    public void Protocol_relative_link_is_not_left_as_a_plain_off_site_link(string markdown)
    {
        // Expected: either neutralised, or opened in a new tab with rel. A bare same-tab off-site href is a bug.
        var html = MarkdownRenderer.Render(markdown);

        Assert.True(!html.Contains("href=\"//evil.example") || html.Contains("rel=\"noopener noreferrer\""), html);
    }
}
