using Waygate.Core;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.LocalAi;

// Installs, starts and updates the AI that runs on this computer.
public sealed class LocalAiService : IDisposable
{
    // Names that no real server can have; the requests are led to the running program.
    private const string TextsHost = "texts.waygate.internal";
    private const string PicturesHost = "pictures.waygate.internal";

    private static readonly TimeSpan UpdateRhythm = TimeSpan.FromDays(7);
    private static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim starting = new(1);
    private readonly SemaphoreSlim changing = new(1);
    private readonly Lock gate = new();
    private readonly LocalAiFolder folder;
    private readonly HttpClient http;
    private readonly ILocalRunner runner;
    private readonly TimeProvider time;
    private readonly ITimer idle;
    private ILocalServer? server;
    private int users;
    private long lastUse;
    private bool isClosed;

    public LocalAiService(string folder, HttpClient http)
        : this(folder, http, new LocalRunner(), TimeProvider.System, LocalModel.All)
    {
    }

    internal LocalAiService(string folder, HttpClient http, ILocalRunner runner, TimeProvider time, IReadOnlyList<LocalModel> known)
    {
        this.folder = new LocalAiFolder(folder, http, known);
        this.http = http;
        this.runner = runner;
        this.time = time;
        this.idle = time.CreateTimer(_ => this.StopWhenIdle(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public static string TextsAddress { get; } = AddressOf(TextsHost);

    public static string PicturesAddress { get; } = AddressOf(PicturesHost);

    public static bool CanInstall(LocalUse use) => ReleaseFeed.Has(use);

    public static bool IsLocal(string address, LocalUse use) => AiEndpoint.IsSame(address, use == LocalUse.Texts ? TextsAddress : PicturesAddress);

    public LocalModel? ModelFor(LocalUse use) => this.folder.ModelFor(use);

    public string? VersionOf(LocalUse use) => this.folder.State.Programs.GetValueOrDefault(use)?.Version;

    // What is still to be loaded, without the small programs.
    public long Missing(IEnumerable<LocalModel> models) => models.SelectMany(m => m.Files).Where(f => !this.folder.Has(f)).Sum(f => f.Size);

    public void Connect() => AiHttp.Local.Service = this;

    public async Task InstallAsync(IReadOnlyList<LocalModel> models, Action<string, int> progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(progress);
        await this.changing.WaitAsync(cancellationToken);
        try
        {
            this.folder.CheckSpace(this.Missing(models));
            foreach (var use in models.Select(m => m.Use).Where(u => this.VersionOf(u) is not { } version || this.folder.FindProgram(u, version) is null))
            {
                var release = await this.FindReleaseAsync(use, cancellationToken);
                await this.folder.LoadAsync(release, use, percent => progress(NameOf(use), percent), cancellationToken);
                if (!await this.runner.CanRunAsync(this.folder.FindProgram(use, release.Version)!, cancellationToken))
                {
                    throw new RuleException("The program for the local AI does not run on this computer.");
                }

                this.folder.Save(this.folder.State.With(use, new InstalledProgram(release.Version, SearchedAt: this.time.GetUtcNow())));
            }

            foreach (var model in models)
            {
                foreach (var file in model.Files.Where(f => !this.folder.Has(f)))
                {
                    await this.folder.LoadAsync(file, percent => progress(model.Name, PercentOf(model, file, percent)), cancellationToken);
                }

                if (this.folder.State.Models.GetValueOrDefault(model.Use) != model.Id)
                {
                    await this.StopAsync(model.Use, cancellationToken);
                    this.folder.Save(this.folder.State.With(model.Use, model.Id));
                }
            }

            this.folder.KeepOnly([.. Enum.GetValues<LocalUse>().Select(this.ModelFor).OfType<LocalModel>()]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RuleException("The local AI could not be saved on this computer.", exception);
        }
        finally
        {
            this.changing.Release();
        }
    }

    // A new version is only loaded here; it is used from the next start on, and the old one stays until then.
    public async Task UpdateAsync(CancellationToken cancellationToken = default)
    {
        if (!await this.changing.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return;
        }

        try
        {
            foreach (var (use, program) in this.folder.State.Programs)
            {
                if (this.time.GetUtcNow() - program.SearchedAt >= UpdateRhythm)
                {
                    this.folder.Save(this.folder.State.With(use, program with { SearchedAt = this.time.GetUtcNow() }));
                    await this.UpdateAsync(use, cancellationToken);
                }
            }
        }
        catch (Exception exception) when (exception is RuleException or IOException or UnauthorizedAccessException)
        {
            // What is installed keeps working; the next search comes by itself.
        }
        finally
        {
            this.changing.Release();
        }
    }

    public async Task StopLeftoversAsync(CancellationToken cancellationToken)
    {
        await this.starting.WaitAsync(cancellationToken);
        try
        {
            LeftoverServers.Stop(this.folder.RunFolder, this.folder.ProgramsFolder);
        }
        finally
        {
            this.starting.Release();
        }
    }

    public async Task RemoveAsync(CancellationToken cancellationToken = default)
    {
        await this.changing.WaitAsync(cancellationToken);
        try
        {
            await this.StopAsync(null, cancellationToken);
            this.folder.Clear();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RuleException("The local AI could not be removed completely. Try again in a moment.", exception);
        }
        finally
        {
            this.changing.Release();
        }
    }

    public void Dispose()
    {
        lock (this.gate)
        {
            this.isClosed = true;
            this.server?.Dispose();
            this.server = null;
        }

        this.idle.Dispose();
        this.starting.Dispose();
        this.changing.Dispose();
    }

    internal static LocalUse? UseOf(Uri? address) => address?.Host switch
    {
        TextsHost => LocalUse.Texts,
        PicturesHost => LocalUse.Pictures,
        _ => null,
    };

    // Texts and pictures never share the memory: most graphics cards have room for only one of them.
    internal async Task<ILocalServer> EnterAsync(LocalUse use, CancellationToken cancellationToken)
    {
        await this.starting.WaitAsync(cancellationToken);
        try
        {
            if (this.Join(use) is { } running)
            {
                return running;
            }

            await this.WaitForSilenceAsync(cancellationToken);
            this.Close();
            var started = await this.StartAsync(use, cancellationToken);
            lock (this.gate)
            {
                if (this.isClosed)
                {
                    started.Dispose();
                    throw new RuleException("Waygate is being closed.");
                }

                this.server = started;
                this.users = 1;
                this.lastUse = this.time.GetTimestamp();
                return started;
            }
        }
        finally
        {
            this.starting.Release();
        }
    }

    internal void Leave(ILocalServer used)
    {
        lock (this.gate)
        {
            if (ReferenceEquals(used, this.server))
            {
                this.users = Math.Max(0, this.users - 1);
                this.lastUse = this.time.GetTimestamp();
            }
        }
    }

    internal void StopWhenIdle()
    {
        lock (this.gate)
        {
            if (this.server is { } idling && this.users == 0 && this.time.GetElapsedTime(this.lastUse) >= IdleTime)
            {
                idling.Dispose();
                this.server = null;
            }
        }
    }

    private static string AddressOf(string host) => $"{Uri.UriSchemeHttp}{Uri.SchemeDelimiter}{host}/v1";

    private static string NameOf(LocalUse use) => use == LocalUse.Texts ? "llama.cpp" : "stable-diffusion.cpp";

    private static int PercentOf(LocalModel model, LocalFile file, int percent)
    {
        var before = model.Files.TakeWhile(f => f != file).Sum(f => f.Size);
        return (int)((before + (file.Size / 100.0 * percent)) * 100 / model.Size);
    }

    private static string[] ArgumentsFor(LocalModel model) => model.Use == LocalUse.Texts
        ? ["--alias", model.Id, "--ctx-size", "32768", "--parallel", "1", "--reasoning", "off", "--no-webui", "--offline"]
        : ["--offload-to-cpu", "--steps", "4", "--cfg-scale", "1.0", "--width", "768", "--height", "768", "--no-media-view"];

    private async Task<ProgramRelease> FindReleaseAsync(LocalUse use, CancellationToken cancellationToken)
    {
        try
        {
            return await ReleaseFeed.NewestAsync(this.http, use, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new RuleException("The programs for the local AI could not be found. Check the internet connection and try again.", exception);
        }
    }

    private async Task UpdateAsync(LocalUse use, CancellationToken cancellationToken)
    {
        var release = await this.FindReleaseAsync(use, cancellationToken);
        var program = this.folder.State.Programs[use];
        if (release.Version == program.Version || release.Version == program.Refused)
        {
            return;
        }

        await this.folder.LoadAsync(release, use, _ => { }, cancellationToken);
        var isGood = await this.runner.CanRunAsync(this.folder.FindProgram(use, release.Version)!, cancellationToken);

        // A server may be starting with this program right now, and it changes the same notes.
        await this.starting.WaitAsync(cancellationToken);
        try
        {
            program = this.folder.State.Programs[use];
            if (!isGood)
            {
                Patience.DeleteFolder(this.folder.ProgramFolder(use, release.Version));
                this.folder.Save(this.folder.State.With(use, program with { Refused = release.Version }));
                return;
            }

            if (program.Previous is not null)
            {
                Patience.DeleteFolder(this.folder.ProgramFolder(use, program.Version));
            }

            this.folder.Save(this.folder.State.With(use, program with { Version = release.Version, Previous = program.Previous ?? program.Version }));
        }
        finally
        {
            this.starting.Release();
        }
    }

    private ILocalServer? Join(LocalUse use)
    {
        lock (this.gate)
        {
            if (this.server is not { IsRunning: true } running || running.Use != use)
            {
                return null;
            }

            this.users++;
            this.lastUse = this.time.GetTimestamp();
            return running;
        }
    }

    private void Close()
    {
        lock (this.gate)
        {
            this.server?.Dispose();
            this.server = null;
            this.users = 0;
        }
    }

    private async Task WaitForSilenceAsync(CancellationToken cancellationToken)
    {
        while (this.IsBusy())
        {
            await Task.Delay(100, cancellationToken);
        }
    }

    private bool IsBusy()
    {
        lock (this.gate)
        {
            return this.server is { IsRunning: true } && this.users > 0 && this.time.GetElapsedTime(this.lastUse) < LongestAnswer;
        }
    }

    private async Task StopAsync(LocalUse? use, CancellationToken cancellationToken)
    {
        await this.starting.WaitAsync(cancellationToken);
        try
        {
            if (use is null || this.server?.Use == use)
            {
                this.Close();
            }
        }
        finally
        {
            this.starting.Release();
        }
    }

    private async Task<ILocalServer> StartAsync(LocalUse use, CancellationToken cancellationToken)
    {
        if (this.ModelFor(use) is not { } model)
        {
            throw new RuleException("The local AI is not set up on this computer. Set it up in the settings.");
        }

        LeftoverServers.Stop(this.folder.RunFolder, this.folder.ProgramsFolder);
        var program = this.folder.State.Programs[use];
        try
        {
            var started = await this.StartAsync(model, program.Version, cancellationToken);
            if (program.Previous is { } old)
            {
                this.folder.Save(this.folder.State.With(use, program with { Previous = null }));
                Patience.DeleteFolder(this.folder.ProgramFolder(use, old));
            }

            return started;
        }
        catch (RuleException) when (program.Previous is not null)
        {
            var started = await this.StartAsync(model, program.Previous, cancellationToken);
            this.folder.Save(this.folder.State.With(use, program with { Version = program.Previous, Previous = null, Refused = program.Version }));
            Patience.DeleteFolder(this.folder.ProgramFolder(use, program.Version));
            return started;
        }
    }

    private async Task<ILocalServer> StartAsync(LocalModel model, string version, CancellationToken cancellationToken)
    {
        var program = this.folder.FindProgram(model.Use, version) ?? throw new RuleException("The program for the local AI is missing. Set it up again in the settings.");
        var files = model.Files.SelectMany(f => new[] { f.Option, Path.GetFullPath(this.folder.ModelFile(f)) });
        return await this.runner.StartAsync(model.Use, program, files.Concat(ArgumentsFor(model)), Path.GetFullPath(this.folder.RunFolder), cancellationToken);
    }
}
