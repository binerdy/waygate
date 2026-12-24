using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core;

namespace Waygate.Infrastructure.Hosting;

// Runs cloudflared, which gives the table a public address for as long as it runs.
public sealed partial class QuickTunnel : IAsyncDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);

    private readonly Process process;

    private QuickTunnel(Process process, Uri address)
    {
        this.process = process;
        this.Address = address;
        process.Exited += (_, _) => this.Ended?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Ended;

    public Uri Address { get; }

    public static async Task<QuickTunnel> StartAsync(int port, string program, CancellationToken cancellationToken = default)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "tunnel", "--no-autoupdate", "--url", string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{port}") })
        {
            start.ArgumentList.Add(argument);
        }

        var found = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.ErrorDataReceived += (_, e) => Read(e.Data, found);
        process.OutputDataReceived += (_, e) => Read(e.Data, found);
        process.Exited += (_, _) => found.TrySetException(new RuleException("The tunnel program stopped before it was ready."));
        try
        {
            process.Start();
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            return new QuickTunnel(process, await found.Task.WaitAsync(StartTimeout, cancellationToken));
        }
        catch (Exception exception)
        {
            Stop(process);
            process.Dispose();
            throw exception is TimeoutException ? new RuleException("The tunnel did not become ready in time.", exception) : exception;
        }
    }

    public ValueTask DisposeAsync()
    {
        Stop(this.process);
        this.process.Dispose();
        return ValueTask.CompletedTask;
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(true);
        }
        catch (InvalidOperationException)
        {
            // It already ended or never started.
        }
    }

    private static void Read(string? line, TaskCompletionSource<Uri> found)
    {
        var match = TunnelAddress().Match(line ?? string.Empty);
        if (match.Success)
        {
            found.TrySetResult(new Uri(match.Value, UriKind.Absolute));
        }
    }

    // Error lines mention api.trycloudflare.com, which is not a tunnel.
    [GeneratedRegex(@"https://(?!api\.)[a-z0-9\-]+\.trycloudflare\.com")]
    private static partial Regex TunnelAddress();
}
