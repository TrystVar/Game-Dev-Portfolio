using System.Text.RegularExpressions;

namespace Portfolio.Web.Content.Models;

public static partial class CvDates
{
    /// <summary>The first four-digit year in a free-text date ("October 2025" gives "2025"); text without one is returned as written.</summary>
    public static string YearOf(string date)
    {
        var match = YearPattern().Match(date);
        return match.Success ? match.Value : date.Trim();
    }

    [GeneratedRegex(@"\b\d{4}\b")]
    private static partial Regex YearPattern();
}
