using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Parsing;

public sealed record ProjectParseResult(Project? Project, bool IsDraft, IReadOnlyList<ContentError> Errors);

/// <summary>Reads one project <c>index.md</c>: a YAML header between <c>---</c> lines, then the Markdown body.</summary>
public static class ProjectParser
{
    private const string Fence = "---";

    public static ProjectParseResult Parse(string file, string text)
    {
        var errors = new List<ContentError>();
        if (!TrySplit(text, out var header, out var body))
        {
            errors.Add(new ContentError(file, string.Empty, "expected a YAML header between '---' lines at the top of the file"));
            return new ProjectParseResult(null, false, errors);
        }

        var fields = YamlFields.Root(header, file, errors, lineOffset: 1);
        if (fields is null)
        {
            return new ProjectParseResult(null, false, errors);
        }

        // Drafts are hidden everywhere, so their other fields are not checked (a placeholder may be incomplete).
        var draft = fields.OptionalBool("draft");
        if (draft && errors.Count == 0)
        {
            return new ProjectParseResult(null, true, []);
        }

        var project = Build(fields, body, draft);
        return new ProjectParseResult(errors.Count == 0 ? project : null, draft, errors);
    }

    private static Project? Build(YamlFields f, string body, bool draft)
    {
        var title = f.RequiredString("title");
        var slug = f.RequiredString("slug");
        var tagline = f.RequiredString("tagline");
        var roles = f.StringList("roles", required: true);
        var team = f.RequiredString("team");
        var engine = f.RequiredString("engine");
        var context = f.RequiredString("context");
        var type = f.RequiredEnum<ProjectType>("type");
        var size = f.OptionalEnum<ProjectSize>("size") ?? ProjectSize.Full;
        // Covers are required for full projects; a mini project may have none (a blank value counts as none).
        var cover = size == ProjectSize.Full ? f.RequiredString("cover") : NullIfBlank(f.OptionalString("cover"));
        var coverAlt = size == ProjectSize.Full ? f.RequiredString("coverAlt") : NullIfBlank(f.OptionalString("coverAlt"));
        var year = f.OptionalInt("year");
        var order = f.OptionalInt("order");
        var featured = f.OptionalBool("featured");
        var url = ReadExternalUrl(f);
        var tags = f.StringList("tags");
        var highlights = f.StringList("highlights");
        var media = f.Items("media").Select(ReadMedia).OfType<ProjectMedia>().ToList();
        var links = f.Items("links").Select(ReadLink).OfType<ProjectLink>().ToList();

        if (title is null || slug is null || tagline is null || roles.Count == 0 || team is null || engine is null
            || context is null || type is null || (size == ProjectSize.Full && (cover is null || coverAlt is null)))
        {
            return null;
        }

        return new Project
        {
            Title = title,
            Slug = slug,
            Tagline = tagline,
            Roles = roles,
            Team = team,
            Engine = engine,
            Context = context,
            Type = type.Value,
            Cover = cover,
            CoverAlt = coverAlt,
            Size = size,
            Body = body,
            Year = year,
            Order = order,
            Featured = featured,
            Draft = draft,
            Url = url,
            Tags = tags,
            Highlights = highlights,
            Media = media,
            Links = links,
        };
    }

    /// <summary>The optional <c>url</c>: absent gives null; present must be an absolute https URL, like every other link.</summary>
    private static string? ReadExternalUrl(YamlFields f)
    {
        var url = f.OptionalString("url");
        if (url is null)
        {
            return null;
        }

        if (!IsAbsoluteHttpsUrl(url.Trim()))
        {
            f.Error("url", "must be an absolute https:// URL");
            return null;
        }

        return url.Trim();
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static ProjectMedia? ReadMedia(YamlFields f)
    {
        var kind = f.RequiredEnum<MediaKind>("kind");
        var src = f.RequiredString("src");
        var alt = f.RequiredString("alt");
        return kind is null || src is null || alt is null ? null : new ProjectMedia { Kind = kind.Value, Src = src, Alt = alt };
    }

    internal static bool IsAbsoluteHttpsUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0;

    internal static ProjectLink? ReadLink(YamlFields f)
    {
        var label = f.RequiredString("label");
        var url = f.RequiredString("url");
        var kind = f.RequiredEnum<LinkKind>("kind");
        if (url is not null && !IsAbsoluteHttpsUrl(url))
        {
            f.Error("url", "must be an absolute https:// URL");
            return null;
        }

        return label is null || url is null || kind is null ? null : new ProjectLink { Label = label, Url = url, Kind = kind.Value };
    }

    /// <summary>Drops leading blank lines and trailing whitespace, keeping the indentation of the first content line.</summary>
    private static string TrimBlankLines(string text)
    {
        var start = 0;
        while (start < text.Length)
        {
            var newline = text.IndexOf('\n', start);
            if (newline < 0 || !string.IsNullOrWhiteSpace(text[start..newline]))
            {
                break;
            }

            start = newline + 1;
        }

        return text[start..].TrimEnd();
    }

    /// <summary>Splits a file into its header and trimmed body. Accepts CRLF and a leading byte order mark.</summary>
    private static bool TrySplit(string text, out string header, out string body)
    {
        header = body = string.Empty;
        var lines = text.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (lines.Length == 0 || lines[0].TrimEnd() != Fence)
        {
            return false;
        }

        var end = Array.FindIndex(lines, 1, l => l.TrimEnd() == Fence);
        if (end < 0)
        {
            return false;
        }

        header = string.Join('\n', lines[1..end]);
        body = TrimBlankLines(string.Join('\n', lines[(end + 1)..]));
        return true;
    }
}
