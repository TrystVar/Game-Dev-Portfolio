namespace Portfolio.Web.Content.Repository;

/// <summary>Startup gate: loads content and refuses (throws) when it has errors.</summary>
public static partial class ContentStartup
{
    /// <summary>
    /// When <c>&lt;contentRoot&gt;/projects</c> does not exist, content is not set up yet: the site starts with empty
    /// content and nothing is validated. An existing (even empty) projects folder is validated in full.
    /// </summary>
    // TODO(issue #22): temporary Stage 1/test allowance. Remove this exemption (and LogNotConfigured) once
    // content/projects exists, because the design says startup fails on bad or missing content.
    public static bool IsConfigured(string contentRoot)
    {
        var projects = Path.Combine(contentRoot, "projects");
        return Directory.Exists(projects) || File.Exists(projects);
    }

    public static IContentStore LoadOrThrow(string contentRoot)
    {
        var result = ContentLoader.Load(contentRoot);
        if (result.Errors.Count > 0 && IsConfigured(contentRoot))
        {
            throw new ContentValidationException(result.Errors);
        }

        return result.Store;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Content folder '{ProjectsFolder}' does not exist; starting with empty content and no validation.")]
    public static partial void LogNotConfigured(ILogger logger, string projectsFolder);
}
