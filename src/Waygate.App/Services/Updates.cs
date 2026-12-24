using System.ComponentModel;
using System.Diagnostics;
using Velopack;
using Velopack.Sources;
using Waygate.Core;

namespace Waygate.App.Services;

public sealed class Updates
{
    private const string Repository = "https://github.com/binerdy/waygate";

    private static readonly TimeSpan Rhythm = TimeSpan.FromMinutes(30);

    private readonly UpdateManager manager = new(new GithubSource(Repository, null, false));

    private UpdateInfo? found;

    public event EventHandler? Changed;

    public bool IsInstalled => this.manager.IsInstalled;

    public string? NewVersion => this.found?.TargetFullRelease.Version.ToString();

    // Installing ends every running Waygate, also one that is hosting a table right now.
    public static bool IsRunningTwice()
    {
        using var own = Process.GetCurrentProcess();
        return Process.GetProcessesByName(own.ProcessName).Count(p => PathOf(p) == Environment.ProcessPath) > 1;
    }

    public async Task SearchAsync()
    {
        if (!this.IsInstalled)
        {
            return;
        }

        try
        {
            this.found = await this.manager.CheckForUpdatesAsync() ?? this.found;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Without internet Waygate still has to work; the next search comes by itself.
            return;
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task WatchAsync()
    {
        if (!this.IsInstalled)
        {
            return;
        }

        using var timer = new PeriodicTimer(Rhythm);
        do
        {
            await this.SearchAsync();
        }
        while (await timer.WaitForNextTickAsync());
    }

    public async Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken = default)
    {
        if (this.found is not { } update)
        {
            return;
        }

        if (IsRunningTwice())
        {
            throw new RuleException("Close the other Waygate window first.");
        }

        try
        {
            await this.manager.DownloadUpdatesAsync(update, progress, cancellationToken).WaitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            throw new RuleException("The update could not be downloaded. Try again later.", exception);
        }
    }

    public void Restart()
    {
        try
        {
            this.manager.ApplyUpdatesAndRestart(this.found?.TargetFullRelease);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new RuleException("The update could not be installed. Try again later.", exception);
        }
    }

    private static string? PathOf(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
