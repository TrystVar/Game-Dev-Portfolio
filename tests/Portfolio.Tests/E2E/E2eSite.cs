using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Portfolio.Tests.E2E;

[CollectionDefinition(Name)]
public sealed class E2eGroup : ICollectionFixture<E2eSite>
{
    public const string Name = "E2E";
}

/// <summary>
/// Starts the real site (Kestrel, a free local port, the real <c>content/</c> folder) as a child process
/// and one headless Chromium that all browser tests share.
/// </summary>
public sealed partial class E2eSite : IAsyncLifetime
{
    private const string InstallHint =
        "Install the Playwright browser once: build the tests, then run "
        + "`pwsh tests/Portfolio.Tests/bin/<Configuration>/net10.0/playwright.ps1 install chromium` "
        + "(Linux: add --with-deps). Or set PORTFOLIO_SKIP_E2E=1 to skip the browser tests.";

    private Process? _server;
    private IPlaywright? _playwright;

    public string BaseUrl { get; private set; } = "";

    public IBrowser Browser { get; private set; } = null!;

    public async Task<IPage> NewPageAsync(int width = 1280, int height = 800)
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl,
            ViewportSize = new ViewportSize { Width = width, Height = height },
        });
        return await context.NewPageAsync();
    }

    /// <summary>
    /// Opens <paramref name="path"/> and checks the page really loaded before anything is scanned:
    /// the HTTP status is the expected one, the network is idle, and the body background is not transparent
    /// (proves the stylesheets were applied, so axe checks contrast on the real page, not an unstyled one).
    /// </summary>
    public async Task<IPage> OpenAsync(string path, int expectedStatus = 200, int width = 1280, int height = 800)
    {
        var page = await NewPageAsync(width, height);
        var response = await page.GotoAsync(path);
        Assert.True(response is not null && response.Status == expectedStatus, $"{path} returned {response?.Status}, expected {expectedStatus}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var background = await page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
        Assert.True(background != "rgba(0, 0, 0, 0)", $"{path}: body background is transparent, so the stylesheets did not apply");
        return page;
    }

    /// <summary>Runs axe (WCAG 2.0 and 2.1, A and AA) on the page and returns the violations.</summary>
    public static async Task<AxeResultItem[]> ScanAsync(IPage page)
    {
        var results = await page.RunAxe(new AxeRunOptions { RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"] } });
        return results.Violations;
    }

    /// <summary>Opens <paramref name="path"/> (see <see cref="OpenAsync"/>) and asserts axe finds no violations.</summary>
    public async Task AssertNoViolationsAsync(string path, int expectedStatus = 200, int width = 1280, int height = 800)
    {
        var page = await OpenAsync(path, expectedStatus, width, height);
        var violations = await ScanAsync(page);
        Assert.True(violations.Length == 0, Describe($"{path} ({width}px)", violations));
    }

    public static string Describe(string label, AxeResultItem[] violations)
    {
        var sb = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"{violations.Length} axe violation(s) on {label}:"));
        foreach (var v in violations)
        {
            sb.Append(CultureInfo.InvariantCulture, $"\n- {v.Id} ({v.Impact}): {v.Help}");
            foreach (var node in v.Nodes)
            {
                sb.Append(CultureInfo.InvariantCulture, $"\n    {node.Target}");
            }
        }

        return sb.ToString();
    }

    public async Task InitializeAsync()
    {
        try
        {
            _playwright = await Playwright.CreateAsync();
            Browser = await _playwright.Chromium.LaunchAsync();
        }
        catch (PlaywrightException ex)
        {
            throw new InvalidOperationException($"Chromium could not be launched ({ex.Message.Split('\n')[0]}). {InstallHint}", ex);
        }

        try
        {
            BaseUrl = await StartServerAsync();
        }
        catch
        {
            // xUnit does not reliably call DisposeAsync when InitializeAsync throws: never leave a child or Chromium behind.
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.CloseAsync();
        }

        _playwright?.Dispose();
        if (_server is { HasExited: false })
        {
            _server.Kill(entireProcessTree: true);
            await _server.WaitForExitAsync();
        }

        _server?.Dispose();
    }

    private async Task<string> StartServerAsync()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "Portfolio.Web.dll");
        var info = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = RepoPaths.WebRoot,
        };
        info.ArgumentList.Add(dll);
        info.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        // Development, not Production: an unpublished build only serves static web assets in Development. In Production the
        // fingerprinted CSS is answered with an empty 200 when the browser sends Accept-Encoding: gzip (the .gz file does not exist),
        // so every page rendered unstyled and the axe colour-contrast and layout checks proved nothing.
        info.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        info.Environment["ASPNETCORE_CONTENTROOT"] = RepoPaths.WebRoot;
        info.Environment["Content__Root"] = Path.Combine(RepoPaths.Root, "content");

        _server = Process.Start(info) ?? throw new InvalidOperationException("The site process did not start.");
        var url = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var log = new List<string>();
        void OnLine(string? line)
        {
            if (line is null)
            {
                return;
            }

            lock (log)
            {
                log.Add(line);
            }

            var m = ListeningLine().Match(line);
            if (m.Success)
            {
                url.TrySetResult(m.Groups[1].Value);
            }
        }

        _server.OutputDataReceived += (_, e) => OnLine(e.Data);
        _server.ErrorDataReceived += (_, e) => OnLine(e.Data);
        _server.BeginOutputReadLine();
        _server.BeginErrorReadLine();

        var exited = _server.WaitForExitAsync();
        using var timeout = new CancellationTokenSource();
        var finished = await Task.WhenAny(url.Task, exited, Task.Delay(TimeSpan.FromSeconds(60), timeout.Token));
        await timeout.CancelAsync();
        if (finished != url.Task)
        {
            string output;
            lock (log)
            {
                output = string.Join('\n', log);
            }

            throw new InvalidOperationException($"The site did not start listening.\n{output}");
        }

        return await url.Task;
    }

    [GeneratedRegex(@"Now listening on:\s*(http://\S+)")]
    private static partial Regex ListeningLine();
}
