namespace Waygate.Infrastructure.Storage.Disk;

// Programs write a file in several steps, so the last one of a burst counts.
internal sealed class DiskWatcher : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);

    private readonly FileSystemWatcher watcher;
    private readonly Timer timer;

    public DiskWatcher(string folder)
    {
        this.timer = new Timer(_ => this.Touched?.Invoke(this, EventArgs.Empty));
        this.watcher = new FileSystemWatcher(folder) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
        this.watcher.Changed += this.OnEvent;
        this.watcher.Created += this.OnEvent;
        this.watcher.Deleted += this.OnEvent;
        this.watcher.Renamed += this.OnEvent;
        this.watcher.Error += (_, _) => this.timer.Change(Quiet, Timeout.InfiniteTimeSpan);
        this.watcher.EnableRaisingEvents = true;
    }

    public event EventHandler? Touched;

    public void Dispose()
    {
        this.watcher.Dispose();
        this.timer.Dispose();
    }

    private void OnEvent(object sender, FileSystemEventArgs e)
    {
        var name = Path.GetFileName(Path.GetDirectoryName(e.FullPath));
        if (name != "system")
        {
            this.timer.Change(Quiet, Timeout.InfiniteTimeSpan);
        }
    }
}
