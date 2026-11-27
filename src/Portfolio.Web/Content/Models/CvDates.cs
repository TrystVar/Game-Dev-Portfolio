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

    /// <summary>"2021 – 2022" for a ledger date column; a single year when start and end fall in the same year ("Present" and other non-year ends are kept as written).</summary>
    public static string Range(string start, string end)
    {
        var from = YearOf(start);
        var to = YearOf(end);
        return string.Equals(from, to, StringComparison.Ordinal) ? from : $"{from} – {to}";
    }

    [GeneratedRegex(@"\b\d{4}\b")]
    private static partial Regex YearPattern();
}
