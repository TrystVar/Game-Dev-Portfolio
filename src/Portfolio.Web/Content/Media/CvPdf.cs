using System.Globalization;

namespace Portfolio.Web.Content.Media;

/// <summary>The uploaded CV PDF (<c>&lt;content&gt;/files/cv.pdf</c>, served at <see cref="UrlPath"/>).</summary>
public sealed record CvPdf(string PhysicalPath, string SizeLabel)
{
    public const string UrlPath = "/files/cv.pdf";

    /// <summary>The PDF when it exists and is not empty; otherwise null (the button is then hidden).</summary>
    public static CvPdf? Find(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "files", "cv.pdf");
        var info = new FileInfo(path);
        return info.Exists && info.Length > 0 ? new CvPdf(path, FormatSize(info.Length)) : null;
    }

    /// <summary>"512 B", "61 KB" (whole KB) or "2.5 MB"; 1024 base.</summary>
    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{Math.Round(bytes / 1024.0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)} KB",
        _ => $"{(bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture)} MB",
    };
}
