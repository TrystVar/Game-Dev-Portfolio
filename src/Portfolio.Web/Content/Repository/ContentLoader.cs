using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Parsing;
using Portfolio.Web.Content.Validation;

namespace Portfolio.Web.Content.Repository;

/// <summary>The store holds whatever parsed; the caller (startup validation) decides whether <paramref name="Errors"/> is fatal.</summary>
public sealed record ContentLoadResult(IContentStore Store, IReadOnlyList<ContentError> Errors);

/// <summary>Reads <c>site.yml</c>, <c>cv.yml</c> and <c>projects/*/index.md</c> from a content folder.</summary>
public static class ContentLoader
{
    private static readonly SiteSettings EmptySite = new() { Name = string.Empty, Tagline = string.Empty, Intro = string.Empty };

    public static ContentLoadResult Load(string contentRoot)
    {
        var errors = new List<ContentError>();
        var site = ReadFile(contentRoot, "site.yml", SiteParser.Parse, errors) ?? EmptySite;
        var cv = ReadFile(contentRoot, "cv.yml", CvParser.Parse, errors) ?? new CvProfile();
        var projects = LoadProjects(Path.Combine(contentRoot, "projects"), errors);
        return new ContentLoadResult(new ContentStore(projects, cv, site), errors);
    }

    private static List<Project> LoadProjects(string projectsDir, List<ContentError> errors)
    {
        var projects = new List<Project>();
        var sources = new List<ProjectSource>();
        if (File.Exists(projectsDir))
        {
            errors.Add(new ContentError(projectsDir, string.Empty, "must be a folder, but it is a file"));
            return projects;
        }

        if (!Directory.Exists(projectsDir))
        {
            errors.Add(new ContentError(projectsDir, string.Empty, "folder not found"));
            return projects;
        }

        List<string> dirs;
        try
        {
            dirs = Directory.EnumerateDirectories(projectsDir).Order(StringComparer.Ordinal).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(new ContentError(projectsDir, string.Empty, $"cannot be read: {ex.Message}"));
            return projects;
        }

        foreach (var dir in dirs)
        {
            if (Path.GetFileName(dir).StartsWith('_'))
            {
                continue;
            }

            var file = Path.Combine(dir, "index.md");
            if (!File.Exists(file))
            {
                errors.Add(new ContentError(dir, string.Empty, "project folder has no index.md"));
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(new ContentError(file, string.Empty, $"cannot be read: {ex.Message}"));
                continue;
            }

            var result = ProjectParser.Parse(file, text);
            errors.AddRange(result.Errors);
            if (!result.IsDraft && result.Project is not null)
            {
                var project = result.Project with { Folder = Path.GetFileName(dir) };
                projects.Add(project);
                sources.Add(new ProjectSource(file, dir, project));
            }
        }

        errors.AddRange(ContentValidator.ValidateProjects(sources, File.Exists));
        return projects;
    }

    private static T? ReadFile<T>(string root, string name, Func<string, string, ParseResult<T>> parse, List<ContentError> errors)
        where T : class
    {
        var path = Path.Combine(root, name);
        if (!File.Exists(path))
        {
            errors.Add(new ContentError(path, string.Empty, "file not found"));
            return null;
        }

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(new ContentError(path, string.Empty, $"cannot be read: {ex.Message}"));
            return null;
        }

        var result = parse(path, text);
        errors.AddRange(result.Errors);
        return result.Value;
    }
}
