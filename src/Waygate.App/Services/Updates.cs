using Velopack;
using Velopack.Sources;

namespace Waygate.App.Services;

public sealed class Updates
{
    private const string Repository = "https://github.com/binerdy/waygate";

    private readonly UpdateManager manager = new(new GithubSource(Repository, null, false));

    private Task<UpdateInfo?>? search;

    public Task<UpdateInfo?> FindAsync() => this.search ??= this.SearchAsync();

    public async Task InstallAsync(UpdateInfo update)
    {
        await this.manager.DownloadUpdatesAsync(update);
        this.manager.ApplyUpdatesAndRestart(update);
    }

    private async Task<UpdateInfo?> SearchAsync()
    {
        if (!this.manager.IsInstalled)
        {
            return null;
        }

        try
        {
            return await this.manager.CheckForUpdatesAsync();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException)
        {
            return null;
        }
    }
}
