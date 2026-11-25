namespace Portfolio.Tests;

internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string WebRoot => Path.Combine(Root, "src", "Portfolio.Web");

    public static string Wwwroot => Path.Combine(WebRoot, "wwwroot");

    public static string ReadCss(string file) => File.ReadAllText(Path.Combine(Wwwroot, "css", file));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Portfolio.Web", "wwwroot")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
    }
}
