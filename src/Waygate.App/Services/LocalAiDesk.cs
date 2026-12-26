using Waygate.Core;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.App.Services;

// Belongs to the app and not to the settings page, so a long download goes on while people play.
public sealed class LocalAiDesk : IDisposable
{
    private static readonly TimeSpan Rhythm = TimeSpan.FromHours(6);

    private readonly AppServices services;
    private CancellationTokenSource? stopping;

    public LocalAiDesk(AppServices services)
    {
        this.services = services;
        this.Service.Connect();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => this.Dispose();
    }

    public event EventHandler? Changed;

    public LocalAiService Service { get; } = new(Path.Combine(AppServices.DataDirectory, "ai"), new HttpClient());

    public bool IsLoading => this.stopping is not null;

    public string Step { get; private set; } = string.Empty;

    public int Percent { get; private set; }

    public string Problem { get; private set; } = string.Empty;

    public void Cancel() => this.stopping?.Cancel();

    public async Task SetUpAsync(IReadOnlyList<LocalModel> models)
    {
        if (this.IsLoading)
        {
            return;
        }

        var source = new CancellationTokenSource();
        this.stopping = source;
        this.Problem = string.Empty;
        this.Report(string.Empty, 0);
        var ui = SynchronizationContext.Current;
        try
        {
            await this.Service.InstallAsync(models, (step, percent) => ui?.Post(_ => this.Report(step, percent), null), source.Token);
            await this.services.ChangeAsync(s => s with { Ai = models.Aggregate(s.Ai, (ai, model) => ai.WithLocal(model)) });
            Toaster.Say(Tr("The AI on this computer is ready."));
        }
        catch (OperationCanceledException)
        {
            // Pressing "Cancel" is no problem; what is loaded stays for the next attempt.
        }
        catch (RuleException exception)
        {
            this.Problem = exception.Message;
        }
        finally
        {
            source.Dispose();
            this.stopping = null;
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task UseAsync(LocalModel model)
    {
        await this.services.ChangeAsync(s => s with { Ai = s.Ai.WithLocal(model) });
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task RemoveAsync()
    {
        await this.Service.RemoveAsync(CancellationToken.None);
        await this.services.ChangeAsync(s => s with { Ai = s.Ai.WithoutLocal(LocalUse.Texts).WithoutLocal(LocalUse.Pictures) });
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task WatchAsync()
    {
        await Task.Run(() => this.Service.StopLeftoversAsync(CancellationToken.None), CancellationToken.None);
        using var timer = new PeriodicTimer(Rhythm);
        do
        {
            await Task.Run(() => this.Service.UpdateAsync(CancellationToken.None), CancellationToken.None);
        }
        while (await timer.WaitForNextTickAsync(CancellationToken.None));
    }

    public void Dispose()
    {
        this.stopping?.Dispose();
        this.Service.Dispose();
    }

    private void Report(string step, int percent)
    {
        this.Step = step;
        this.Percent = percent;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }
}
