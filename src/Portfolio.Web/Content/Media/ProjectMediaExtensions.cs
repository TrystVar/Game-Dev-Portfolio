using Microsoft.Net.Http.Headers;

namespace Portfolio.Web.Content.Media;

public static class ProjectMediaExtensions
{
    public const string RequestPath = "/media";

    /// <summary>Content-folder setting; relative paths resolve against the app's content root. Defaults to <c>content</c>.</summary>
    public const string ContentRootKey = "Content:Root";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(30);

    /// <summary>Resolves the content folder from configuration (see <see cref="ContentRootKey"/>).</summary>
    public static string ResolveContentRoot(IConfiguration configuration, string appContentRoot)
    {
        var configured = configuration[ContentRootKey];
        return Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? "content" : configured, appContentRoot);
    }

    /// <summary>
    /// Serves project media from <c>&lt;contentRoot&gt;/projects/&lt;slug&gt;/</c> under <c>/media/&lt;slug&gt;/</c>.
    /// Does nothing when the projects folder does not exist, so the site still starts without content.
    /// </summary>
    public static IApplicationBuilder UseProjectMedia(this IApplicationBuilder app, string contentRoot, Func<string, bool> isVisibleSlug)
    {
        var projectsRoot = Path.Combine(contentRoot, "projects");
        if (!Directory.Exists(projectsRoot))
        {
            return app;
        }

        var provider = new ProjectMediaFileProvider(projectsRoot, isVisibleSlug);
        app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>()
            .ApplicationStopped.Register(provider.Dispose);

        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = provider,
            RequestPath = RequestPath,
            ServeUnknownFileTypes = false,
            OnPrepareResponse = ctx =>
                ctx.Context.Response.Headers[HeaderNames.CacheControl] = $"public,max-age={(int)CacheDuration.TotalSeconds}",
        });
    }
}
