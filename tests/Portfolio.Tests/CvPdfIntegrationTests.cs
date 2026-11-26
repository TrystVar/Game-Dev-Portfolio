using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Portfolio.Tests;

/// <summary>Issue #32: the /files/cv.pdf endpoint and the /cv download button, with and without the PDF on disk.</summary>
public sealed class CvPdfIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "portfolio-cvpdf-" + Guid.NewGuid().ToString("N"));

    public CvPdfIntegrationTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "projects"));
        File.WriteAllText(Path.Combine(_root, "site.yml"), "name: N\ntagline: T\nintro: I\n");
        File.WriteAllText(Path.Combine(_root, "cv.yml"), "experience: []\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void AddPdf()
    {
        Directory.CreateDirectory(Path.Combine(_root, "files"));
        File.WriteAllBytes(Path.Combine(_root, "files", "cv.pdf"), new byte[2048]);
    }

    private HttpClient CreateClient() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Content:Root", _root)).CreateClient();

    [Fact]
    public async Task Pdf_is_served_as_application_pdf_and_the_cv_page_shows_the_download_button()
    {
        AddPdf();
        using var client = CreateClient();

        var pdf = await client.GetAsync("/files/cv.pdf");
        var page = await client.GetAsync("/cv");

        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var link = TestSite.Anchor().Matches(await page.Content.ReadAsStringAsync())
            .Single(m => TestSite.Attr(m.Groups[1].Value, "href") == "/files/cv.pdf");
        Assert.Contains("download", link.Groups[1].Value);
        Assert.Contains("Download PDF", link.Groups[2].Value);
        Assert.Contains("(2 KB)", link.Groups[2].Value);
    }

    [Fact]
    public async Task Missing_pdf_returns_404_and_the_cv_page_has_no_button()
    {
        using var client = CreateClient();

        var pdf = await client.GetAsync("/files/cv.pdf");
        var page = await client.GetAsync("/cv");

        Assert.Equal(HttpStatusCode.NotFound, pdf.StatusCode);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.DoesNotContain("/files/cv.pdf", await page.Content.ReadAsStringAsync());
    }
}
