using System.Text.RegularExpressions;

namespace Portfolio.Tests;

/// <summary>Facts about the rendered site and small HTML helpers shared by the page tests.</summary>
internal static partial class TestSite
{
    public const string NoteText = "email hidden due to spam bots :(";

    public static readonly string[] FooterHrefs =
    [
        "https://trystvar.itch.io/",
        "https://github.com/TrystVar",
        "https://www.linkedin.com/in/parsa-fadaeikhedmat-b52772174/",
    ];

    /// <summary>Every page that renders the shared layout.</summary>
    public static TheoryData<string> AllPages => new() { "/", "/cv", "/Error" };

    /// <summary>The routed pages (without the error page).</summary>
    public static TheoryData<string> RoutedPages => new() { "/", "/cv" };

    /// <summary>Matches an anchor: group 1 is its attributes, group 2 its inner HTML.</summary>
    [GeneratedRegex(@"<a\s([^>]*)>(.*?)</a>", RegexOptions.Singleline)]
    public static partial Regex Anchor();

    /// <summary>Value of the attribute <paramref name="name"/> in an attribute string, or "" when absent.</summary>
    public static string Attr(string attributes, string name)
    {
        var m = Regex.Match(attributes, $@"(?:^|\s){name}=""([^""]*)""");
        return m.Success ? m.Groups[1].Value : string.Empty;
    }

    /// <summary>The markup from the first <paramref name="start"/> up to the next <paramref name="end"/>.</summary>
    public static string Between(string html, string start, string end)
    {
        var s = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(s >= 0, $"{start} not found");
        var e = html.IndexOf(end, s, StringComparison.Ordinal);
        Assert.True(e > s, $"{end} not found");
        return html[s..e];
    }

    /// <summary>
    /// What a visitor sees on the home page: the server renders every project and marks the ones the query filters out
    /// <c>hidden</c> (filter.js reveals them), so drop hidden cards, capsules and wrappers before asserting on a filtered page.
    /// </summary>
    public static string WithoutHidden(string html)
    {
        html = Regex.Replace(html, @"<section class=""project-capsules""[^>]* hidden[^>]*>.*?</section>", "", RegexOptions.Singleline);
        html = Regex.Replace(html, @"<article [^>]* hidden=""hidden""[^>]*>.*?</article>", "", RegexOptions.Singleline);
        return Regex.Replace(html, @"<div class=""project-grid""[^>]* hidden[^>]*>\s*</div>", "");
    }
}
