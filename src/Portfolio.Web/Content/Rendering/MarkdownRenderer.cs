using System.Net;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Portfolio.Web.Content.Rendering;

/// <summary>
/// Renders Markdown with raw HTML disabled and unsafe link schemes neutralised.
/// </summary>
public static class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .Build();

    private static readonly string[] SafeSchemes = ["http", "https", "mailto"];

    public static string Render(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        try
        {
            var document = Markdown.Parse(markdown, Pipeline);
            foreach (var link in document.Descendants<LinkInline>().ToList())
            {
                if (IsSafe(link.Url))
                {
                    continue;
                }

                if (link.IsImage)
                {
                    // No image to show: fall back to the alt text as literal text.
                    link.ReplaceBy(new LiteralInline(AltText(link)));
                }
                else
                {
                    link.Url = "#";
                }
            }

            foreach (var autolink in document.Descendants<AutolinkInline>().ToList())
            {
                if (!autolink.IsEmail && !IsSafe(autolink.Url))
                {
                    autolink.ReplaceBy(new LiteralInline(autolink.Url));
                }
            }

            return document.ToHtml(Pipeline);
        }
        catch (ArgumentException)
        {
            // Markdig rejects pathologically nested input; show it as plain text instead.
            return "<p>" + WebUtility.HtmlEncode(markdown) + "</p>\n";
        }
    }

    private static string AltText(LinkInline image) =>
        string.Concat(image.Descendants().Select(inline => inline switch
        {
            LiteralInline literal => literal.Content.ToString(),
            CodeInline code => code.Content,
            _ => string.Empty,
        }));

    private static bool IsSafe(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        var trimmed = url.Trim();
        var colon = trimmed.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return true; // relative
        }

        // A ':' after '/', '?' or '#' is part of a relative reference, not a scheme.
        var firstDelimiter = trimmed.IndexOfAny(['/', '?', '#']);
        if (firstDelimiter >= 0 && firstDelimiter < colon)
        {
            return true;
        }

        return SafeSchemes.Contains(trimmed[..colon].Trim(), StringComparer.OrdinalIgnoreCase);
    }
}
