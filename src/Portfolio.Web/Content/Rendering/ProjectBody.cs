using System.Text.RegularExpressions;

namespace Portfolio.Web.Content.Rendering;

/// <summary>
/// Splits a project body into the write-up and the "What I learned" section.
/// The section starts at a level-2 "What I learned" heading and runs until the next
/// level-2 heading; headings inside fenced code are ignored. Only ATX headings
/// ("## ...") are recognised, not setext headings (text underlined with "---").
/// </summary>
public static partial class ProjectBody
{
    private const string LearnedHeading = "what i learned";

    public static (string WriteUp, string Learned) Split(string body)
    {
        var lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        var before = new List<string>();
        var learned = new List<string>();
        var after = new List<string>();

        var target = before;
        var learnedFound = false;
        var inLearned = false;
        char fenceChar = '\0';
        var fenceLength = 0;

        foreach (var line in lines)
        {
            if (fenceChar != '\0')
            {
                if (IsClosingFence(line, fenceChar, fenceLength))
                {
                    fenceChar = '\0';
                }
            }
            else if (TryOpenFence(line, out fenceChar, out fenceLength))
            {
                // fence opened; the line itself belongs to the current section
            }
            else if (H2Regex().Match(line) is { Success: true } heading)
            {
                if (inLearned)
                {
                    inLearned = false;
                    target = after;
                }
                else if (!learnedFound && StripClosingSequence(heading.Groups[1].Value).Equals(LearnedHeading, StringComparison.OrdinalIgnoreCase))
                {
                    learnedFound = true;
                    inLearned = true;
                    target = learned;
                    continue; // the heading line itself is dropped
                }
            }

            target.Add(line);
        }

        var writeUp = string.Join("\n\n", new[] { Join(before), Join(after) }.Where(p => p.Length > 0));
        return (writeUp, Join(learned));
    }

    private static string StripClosingSequence(string text)
    {
        var trimmed = text.Trim(' ', '\t');
        var withoutHashes = trimmed.TrimEnd('#');
        if (withoutHashes.Length == trimmed.Length)
        {
            return trimmed;
        }

        // The closing sequence must be the whole content or preceded by whitespace.
        if (withoutHashes.Length == 0)
        {
            return string.Empty;
        }

        return withoutHashes[^1] is ' ' or '\t' ? withoutHashes.TrimEnd(' ', '\t') : trimmed;
    }

    private static string Join(List<string> lines) => string.Join('\n', lines).Trim();

    private static bool TryOpenFence(string line, out char fenceChar, out int fenceLength)
    {
        var m = FenceRegex().Match(line);
        if (m.Success)
        {
            var run = m.Groups[1].Value;
            // A backtick fence's info string may not contain backticks.
            if (run[0] != '`' || !m.Groups[2].Value.Contains('`', StringComparison.Ordinal))
            {
                fenceChar = run[0];
                fenceLength = run.Length;
                return true;
            }
        }

        fenceChar = '\0';
        fenceLength = 0;
        return false;
    }

    private static bool IsClosingFence(string line, char fenceChar, int fenceLength)
    {
        var m = FenceRegex().Match(line);
        return m.Success
            && m.Groups[1].Value[0] == fenceChar
            && m.Groups[1].Value.Length >= fenceLength
            && string.IsNullOrWhiteSpace(m.Groups[2].Value);
    }

    [GeneratedRegex(@"^ {0,3}(`{3,}|~{3,})(.*)$")]
    private static partial Regex FenceRegex();

    [GeneratedRegex(@"^ {0,3}##(?!#)(?:[ \t]+(.*))?$")]
    private static partial Regex H2Regex();
}
