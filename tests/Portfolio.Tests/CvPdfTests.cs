using Portfolio.Web.Content.Media;

namespace Portfolio.Tests;

public sealed class CvPdfTests
{
    [Theory]
    [InlineData(1, "1 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(62835, "61 KB")]
    [InlineData(1048575, "1024 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(2621440, "2.5 MB")]
    public void FormatSize_is_human_readable(long bytes, string expected) =>
        Assert.Equal(expected, CvPdf.FormatSize(bytes));

    [Fact]
    public void Find_returns_null_when_the_file_is_missing()
    {
        var root = Path.Combine(Path.GetTempPath(), "cvpdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.Null(CvPdf.Find(root));
            Directory.CreateDirectory(Path.Combine(root, "files"));
            File.WriteAllBytes(Path.Combine(root, "files", "cv.pdf"), []);
            Assert.Null(CvPdf.Find(root));
            File.WriteAllBytes(Path.Combine(root, "files", "cv.pdf"), new byte[2048]);
            var found = CvPdf.Find(root);
            Assert.NotNull(found);
            Assert.Equal("2 KB", found.SizeLabel);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
