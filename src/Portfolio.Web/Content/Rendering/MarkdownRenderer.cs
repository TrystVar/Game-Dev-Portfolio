using System.Net;
using Markdig;
using Markdig.Renderers.Html;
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

    /// <param name="markdown">Untrusted Markdown source.</param>
    /// <param name="demoteHeadings">Extra levels to push headings down (for content nested under a page heading).</param>
    public static string Render(string markdown, int demoteHeadings = 0)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        try
        {
            var document = Markdown.Parse(markdown, Pipeline);

            // The page template owns the single h1; a body heading never adds another.
            foreach (var heading in document.Descendants<HeadingBlock>().ToList())
            {
                heading.Level = Math.Clamp(Math.Max(heading.Level, 2) + demoteHeadings, 2, 6);
            }

            foreach (var link in document.Descendants<LinkInline>().ToList())
            {
                if (IsSafe(link.Url))
                {
                    if (!link.IsImage && IsExternal(link.Url))
                    {
                        OpenInNewTab(link);
                    }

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
                if (autolink.IsEmail)
                {
                    continue;
                }

                if (!IsSafe(autolink.Url))
                {
                    autolink.ReplaceBy(new LiteralInline(autolink.Url));
                }
                else if (IsExternal(autolink.Url))
                {
                    // Re-express as a normal link so it gets the same new-tab treatment.
                    var link = new LinkInline { Url = autolink.Url };
                    link.AppendChild(new LiteralInline(autolink.Url));
                    autolink.ReplaceBy(link);
                    OpenInNewTab(link);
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

    private static bool IsExternal(string? url) =>
        url is not null
        && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    private static void OpenInNewTab(LinkInline link)
    {
        var attributes = link.GetAttributes();
        attributes.AddProperty("target", "_blank");
        attributes.AddProperty("rel", "noopener noreferrer");
        link.AppendChild(new HtmlInline("<span class=\"visually-hidden\"> (opens in a new tab)</span>"));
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
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return false; // protocol-relative: an off-site link without a scheme
        }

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
