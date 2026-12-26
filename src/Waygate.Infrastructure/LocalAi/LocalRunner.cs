using System.ComponentModel;
using System.Diagnostics;

namespace Waygate.Infrastructure.LocalAi;

internal sealed class LocalRunner : ILocalRunner
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(30);

    public async Task<bool> CanRunAsync(string program, CancellationToken cancellationToken)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo(program, "--help") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(program) } };
        try
        {
            process.Start();
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            await process.WaitForExitAsync(cancellationToken).WaitAsync(ProbeTimeout, cancellationToken);
            return process.ExitCode == 0;
        }
        catch (Exception exception) when (exception is Win32Exception or TimeoutException)
        {
            return false;
        }
        finally
        {
            LocalServer.Stop(process);
        }
    }

    public async Task<ILocalServer> StartAsync(LocalUse use, string program, IEnumerable<string> arguments, string runFolder, CancellationToken cancellationToken) =>
        await LocalServer.StartAsync(use, program, arguments, runFolder, cancellationToken);
}
