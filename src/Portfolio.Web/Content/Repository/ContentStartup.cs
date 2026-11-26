namespace Portfolio.Web.Content.Repository;

/// <summary>Startup gate: loads content and refuses (throws) when it has errors.</summary>
public static class ContentStartup
{
    public static IContentStore LoadOrThrow(string contentRoot)
    {
        var result = ContentLoader.Load(contentRoot);
        if (result.Errors.Count > 0)
        {
            throw new ContentValidationException(result.Errors);
        }

        return result.Store;
    }
}
