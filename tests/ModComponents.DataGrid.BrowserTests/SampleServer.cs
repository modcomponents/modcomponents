using System.Diagnostics;
using System.Net;

namespace ModComponents.DataGrid.BrowserTests;

/// <summary>
/// Serves the standalone WebAssembly sample for the tests. Set MODGRID_URL to use a server that is already running;
/// otherwise this starts the sample on a free port and stops it afterwards.
/// </summary>
[SetUpFixture]
public sealed class SampleServer
{
    private static Process? _process;

    public static string BaseUrl { get; private set; } = "";

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        var existing = Environment.GetEnvironmentVariable("MODGRID_URL");
        if (!string.IsNullOrWhiteSpace(existing))
        {
            BaseUrl = existing.TrimEnd('/') + "/";
            return;
        }

        var port = FreePort();
        BaseUrl = $"http://localhost:{port}/";

        var root = RepoRoot();
        _process = Process.Start(new ProcessStartInfo("dotnet", $"run --no-build --project \"{Path.Combine(root, "samples", "WasmStandalone")}\" --urls {BaseUrl}")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("Could not start the sample.");
        _process.OutputDataReceived += (_, _) => { };
        _process.ErrorDataReceived += (_, _) => { };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        using var http = new HttpClient();
        var deadline = DateTime.UtcNow.AddSeconds(120);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if ((await http.GetAsync(BaseUrl)).StatusCode == HttpStatusCode.OK) return;
            }
            catch (HttpRequestException)
            {
                // not listening yet
            }

            await Task.Delay(500);
        }

        throw new TimeoutException($"The sample did not start at {BaseUrl}.");
    }

    [OneTimeTearDown]
    public void Stop()
    {
        if (_process is { HasExited: false })
            _process.Kill(entireProcessTree: true);
        _process?.Dispose();
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModComponents.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
