using System.Text.RegularExpressions;
using Portfolio.Web.Content.Rendering;

namespace Portfolio.Tests;

public partial class RealProjectBodiesTests
{
    [GeneratedRegex("""(href|src)\s*=\s*["']?\s*(javascript|vbscript|data)\s*:""", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousTarget();

    public static TheoryData<string> ProjectFiles()
    {
        var data = new TheoryData<string>();
        var root = Path.Combine(RepoPaths.Root, "content", "projects");
        foreach (var dir in Directory.GetDirectories(root).Where(d => !Path.GetFileName(d).StartsWith('_')).Order(StringComparer.Ordinal))
        {
            var file = Path.Combine(dir, "index.md");
            if (File.Exists(file))
            {
                data.Add(Path.GetRelativePath(RepoPaths.Root, file));
            }
        }

        return data;
    }

    private static string BodyOf(string relativePath)
    {
        var text = File.ReadAllText(Path.Combine(RepoPaths.Root, relativePath)).Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.StartsWith("---\n", text);
        var end = text.IndexOf("\n---", 4, StringComparison.Ordinal);
        Assert.True(end > 0, "front matter is not closed");
        return text[(end + 4)..];
    }

    [Fact]
    public void At_least_one_real_project_is_discovered()
    {
        Assert.NotEmpty(ProjectFiles());
    }

    [Theory]
    [MemberData(nameof(ProjectFiles))]
    public void Real_body_splits_and_renders_without_throwing_or_live_script(string relativePath)
    {
        var body = BodyOf(relativePath);

        var (writeUp, learned) = ProjectBody.Split(body);
        var writeUpHtml = MarkdownRenderer.Render(writeUp);
        var learnedHtml = MarkdownRenderer.Render(learned);

        foreach (var html in new[] { writeUpHtml, learnedHtml })
        {
            Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("onerror=", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotMatch(DangerousTarget(), html);
        }

        Assert.DoesNotContain("## What I learned", writeUp, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.IsNullOrWhiteSpace(learned), string.IsNullOrEmpty(learnedHtml));
    }
}
