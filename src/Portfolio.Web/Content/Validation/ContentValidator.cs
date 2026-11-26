using System.Globalization;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;

namespace Portfolio.Web.Content.Validation;

/// <summary>Cross-field and cross-file checks on parsed projects. Pure: file existence is supplied by the caller.</summary>
public static class ContentValidator
{
    public static IReadOnlyList<ContentError> ValidateProjects(IReadOnlyList<ProjectSource> sources, Func<string, bool> fileExists)
    {
        var errors = new List<ContentError>();
        var firstFileBySlug = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            var p = source.Project;
            if (!string.Equals(p.Slug, p.Folder, StringComparison.Ordinal))
            {
                errors.Add(new ContentError(source.File, "slug", $"'{p.Slug}' must match the folder name '{p.Folder}'"));
            }

            if (!firstFileBySlug.TryAdd(p.Slug, source.File))
            {
                errors.Add(new ContentError(source.File, "slug", $"duplicate slug '{p.Slug}' (already used by {firstFileBySlug[p.Slug]})"));
            }

            CheckTeam(source, errors);
            if (p.Cover is not null)
            {
                CheckFile(source, "cover", p.Cover, fileExists, errors, FileRole.Picture);
            }

            for (var i = 0; i < p.Media.Count; i++)
            {
                if (p.Media[i].Kind == MediaKind.Youtube)
                {
                    if (!ProjectParser.IsAbsoluteHttpsUrl(p.Media[i].Src))
                    {
                        errors.Add(new ContentError(source.File, $"media[{i}].src", "must be an absolute https:// URL"));
                    }
                }
                else
                {
                    CheckFile(source, $"media[{i}].src", p.Media[i].Src, fileExists, errors, p.Media[i].Kind == MediaKind.Video ? FileRole.Video : FileRole.Picture);
                }
            }
        }

        return errors;
    }

    private static void CheckTeam(ProjectSource source, List<ContentError> errors)
    {
        var p = source.Project;
        var isSolo = string.Equals(p.Team, "solo", StringComparison.Ordinal);
        if (p.Type == ProjectType.Solo && !isSolo)
        {
            errors.Add(new ContentError(source.File, "team", $"'type: solo' requires 'team: solo' (found '{p.Team}')"));
        }
        else if (!isSolo && !(int.TryParse(p.Team, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size >= 1))
        {
            errors.Add(new ContentError(source.File, "team", $"'{p.Team}' must be 'solo' or a whole number of at least 1"));
        }
    }

    private static void CheckFile(ProjectSource source, string field, string relative, Func<string, bool> fileExists, List<ContentError> errors, FileRole role)
    {
        var folder = Path.GetFullPath(source.Directory);
        var full = Path.GetFullPath(Path.Combine(folder, relative));
        var projectsDir = Path.GetDirectoryName(folder)!;
        var slugFolder = Path.GetFileName(folder);
        if (Path.IsPathRooted(relative)
            || !MediaPathRules.AreServableSegments(relative.Split('/'))
            || !full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            errors.Add(new ContentError(source.File, field, $"'{relative}' must be a file inside the project folder"));
        }
        else if (!MediaExtensions.IsAllowed(relative))
        {
            errors.Add(new ContentError(source.File, field, $"'{relative}' must be one of: {string.Join(", ", MediaExtensions.All)}"));
        }
        else if (IsVideoFile(relative) != (role == FileRole.Video))
        {
            errors.Add(new ContentError(source.File, field, role == FileRole.Video
                ? $"'{relative}' must be an .mp4 file for 'kind: video'"
                : $"'{relative}' is a video; this field needs an image (use 'kind: video' for .mp4 files, and a picture for the cover)"));
        }
        else if (!fileExists(full))
        {
            errors.Add(new ContentError(source.File, field, $"file '{relative}' not found in the project folder"));
        }
        else if (!LinkGuard.HasNoLinks(projectsDir, [slugFolder, .. relative.Split('/')]))
        {
            errors.Add(new ContentError(source.File, field, $"'{relative}' is, or passes through, a symbolic link; links are not allowed in project folders"));
        }
    }

    private static bool IsVideoFile(string relative) => string.Equals(Path.GetExtension(relative), ".mp4", StringComparison.OrdinalIgnoreCase);

    private enum FileRole
    {
        Picture,
        Video,
    }
}
