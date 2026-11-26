using System.Text.RegularExpressions;
using Portfolio.Web.Content.Rendering;

namespace Portfolio.Tests;

public partial class MarkdownRendererEdgeCaseTests
{
    // A live dangerous target: an href/src attribute whose value starts with a script-capable scheme.
    [GeneratedRegex("""(href|src)\s*=\s*["']?\s*(javascript|vbscript|data)\s*:""", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousTarget();

    [GeneratedRegex("<(script|img|iframe|b|svg|style|div)\\b", RegexOptions.IgnoreCase)]
    private static partial Regex LiveHtml();

    [Theory]
    [InlineData("[x](JaVaScRiPt:alert(1))")]
    [InlineData("[x](  javascript:alert(1))")]
    [InlineData("[x](<javascript:alert(1)>)")]
    [InlineData("[x](java&#115;cript:alert(1))")]
    [InlineData("[x](java&#x73;cript:alert(1))")]
    [InlineData("[x](&#106;avascript:alert(1))")]
    [InlineData("[x](javascript&colon;alert(1))")]
    [InlineData("[x](javascript&#58;alert(1))")]
    [InlineData("[x](%6Aavascript:alert(1))")]
    [InlineData("[x](data:text/html,<script>alert(1)</script>)")]
    [InlineData("[x](DATA:text/html;base64,PHNjcmlwdD4=)")]
    [InlineData("[x](vbscript:msgbox(1))")]
    [InlineData("[x](VBScript:msgbox(1))")]
    [InlineData("![x](data:image/svg+xml;base64,PHN2Zz4=)")]
    [InlineData("![x](JAVASCRIPT:alert(1))")]
    [InlineData("![x](vbscript:x)")]
    [InlineData("[x][r]\n\n[r]: javascript:alert(1)")]
    [InlineData("[x][r]\n\n[r]: JavaScript:alert(1) \"title\"")]
    [InlineData("![x][r]\n\n[r]: data:text/html,hi")]
    [InlineData("[r]\n\n[r]: vbscript:x")]
    [InlineData("[x](javascript:alert(1) \"t\")")]
    public void Dangerous_targets_are_never_live_in_links_images_and_references(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotMatch(DangerousTarget(), html);
    }

    [Theory]
    [InlineData("<javascript:alert(1)>")]
    [InlineData("<JAVASCRIPT:alert(1)>")]
    [InlineData("<vbscript:msgbox(1)>")]
    [InlineData("<data:text/html,hi>")]
    [InlineData("see <javascript:alert(document.cookie)> now")]
    public void Dangerous_autolinks_are_not_live(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotMatch(DangerousTarget(), html);
    }

    [Theory]
    [InlineData("<https://example.com/a>", "href=\"https://example.com/a\"")]
    [InlineData("<mailto:a@b.c>", "href=\"mailto:a@b.c\"")]
    [InlineData("<a@b.c>", "href=\"mailto:a@b.c\"")]
    public void Safe_autolinks_are_kept(string markdown, string expected)
    {
        Assert.Contains(expected, MarkdownRenderer.Render(markdown));
    }

    [Theory]
    [InlineData("[a](/x:y)")]
    [InlineData("[a](?q=javascript:1)")]
    [InlineData("[a](#javascript:1)")]
    [InlineData("[a](page.html)")]
    public void Relative_references_containing_colons_are_kept(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotContain("href=\"#\"", html);
    }

    [Fact]
    public void Neutralised_link_keeps_its_text_and_is_inert()
    {
        var html = MarkdownRenderer.Render("[click me](javascript:alert(1))");

        Assert.Contains("click me", html);
        Assert.DoesNotMatch(DangerousTarget(), html);
    }

    [Theory]
    [InlineData("&lt;script&gt;alert(1)&lt;/script&gt;")]
    [InlineData("&#60;script&#62;alert(1)&#60;/script&#62;")]
    [InlineData("&amp;lt;script&amp;gt;")]
    public void Html_entities_never_become_live_tags(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("[<script>alert(1)</script>](https://example.com)")]
    [InlineData("[<img src=x onerror=alert(1)>](https://example.com)")]
    [InlineData("[x](https://example.com \"<script>alert(1)</script>\")")]
    [InlineData("[x](https://example.com \"\\\" onmouseover=\\\"alert(1)\")")]
    [InlineData("**<b onclick=x()>bold</b>**")]
    [InlineData("<!-- comment --><script>x</script>")]
    [InlineData("<iframe src=\"https://evil.example\"></iframe>")]
    [InlineData("<svg onload=alert(1)>")]
    [InlineData("<style>body{display:none}</style>")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>")]
    [InlineData("<![CDATA[<script>x</script>]]>")]
    [InlineData("<?php echo 1 ?>")]
    public void Raw_html_in_odd_positions_is_not_live(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotMatch(LiveHtml(), html);
        Assert.DoesNotContain("<style", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<svg", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<a href=\"javascript", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Html_in_image_alt_text_stays_inside_the_alt_attribute()
    {
        var html = MarkdownRenderer.Render("![<img src=x onerror=alert(1)> \"quoted\"](https://example.com/a.png)");

        Assert.Equal(1, Regex.Count(html, "<img", RegexOptions.IgnoreCase));
        Assert.DoesNotContain("alt=\"<", html, StringComparison.Ordinal);
        Assert.DoesNotMatch("""\salt="[^"]*"[^>]*\sonerror""", html);
    }

    [Fact]
    public void Raw_html_in_a_block_is_escaped_not_dropped_silently_into_markup()
    {
        var html = MarkdownRenderer.Render("<div>\n<script>alert(1)</script>\n</div>");

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<div", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Code_spans_and_fences_show_html_as_text()
    {
        var html = MarkdownRenderer.Render("`<script>x</script>`\n\n```html\n<script>x</script>\n```\n\n    <b>indented</b>");

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void Crlf_input_renders_the_same_structure()
    {
        var html = MarkdownRenderer.Render("## Title\r\n\r\nPara one.\r\n\r\n- a\r\n- b\r\n");

        Assert.Contains("Title</h2>", html);
        Assert.Contains("<li>a</li>", html);
        Assert.Contains("<li>b</li>", html);
    }

    [Fact]
    public void Unicode_text_is_preserved()
    {
        var html = MarkdownRenderer.Render("Åsa spelar “spel” \U0001F3AE 中文 مرحبا");

        Assert.Contains("Åsa", html);
        Assert.Contains("\U0001F3AE", html);
        Assert.Contains("中文", html);
    }

    [Fact]
    public void Very_long_input_does_not_throw()
    {
        var markdown = string.Concat(Enumerable.Repeat("Paragraph with *emphasis* and [a link](https://example.com).\n\n", 20_000));

        var html = MarkdownRenderer.Render(markdown);

        Assert.StartsWith("<p>", html);
    }

    [Fact]
    public void Excessively_nested_lists_fall_back_to_escaped_plain_text()
    {
        var markdown = string.Concat(Enumerable.Repeat("- ", 100_000)) + "<script>x</script> & y";

        var html = MarkdownRenderer.Render(markdown);

        Assert.StartsWith("<p>- - ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<ul", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;x&lt;/script&gt; &amp; y", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Pathological_nesting_does_not_throw()
    {
        var markdown = new string('[', 5_000) + new string('*', 5_000) + new string('>', 2_000) + "\n" + new string('(', 5_000);

        var exception = Record.Exception(() => MarkdownRenderer.Render(markdown));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("a\0b <script>x</script>")]
    [InlineData("\uD800 lone surrogate")]
    [InlineData("[x](\0javascript:alert(1))")]
    public void Control_characters_and_bad_surrogates_do_not_throw_or_go_live(string markdown)
    {
        var html = MarkdownRenderer.Render(markdown);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(DangerousTarget(), html);
    }

    [Fact]
    public void Render_is_deterministic()
    {
        const string md = "## A\n\n[x](https://example.com)\n\n- one\n- two";

        Assert.Equal(MarkdownRenderer.Render(md), MarkdownRenderer.Render(md));
    }
}
