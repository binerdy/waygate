using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core;

namespace Waygate.App.Views;

public sealed partial class StartView : Grid
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly AppServices services;
    private readonly TextBlock status = Ui.Soft(Tr("Looking for updates…"), 16);
    private readonly ProgressBar progress = new() { Width = 320, Maximum = 100, IsIndeterminate = true, HorizontalAlignment = HorizontalAlignment.Left };

    public StartView(AppServices services)
    {
        this.services = services;
        this.RequestedTheme = ElementTheme.Dark;
        this.Background = Ui.Brush("StageBrush");
        this.Children.Add(new Backdrop());
    }

    // Comes back only when Waygate should open as it is; an update ends the program and starts it again.
    public async Task UpdateAsync()
    {
        using var skipping = new CancellationTokenSource();
        var skip = Ui.Link(Tr("Start without updating"), skipping.Cancel);
        skip.HorizontalAlignment = HorizontalAlignment.Left;
        var column = Ui.Column(16, Ui.Display("Waygate", 54, "AccentBrush"), this.status, this.progress, skip);
        column.HorizontalAlignment = HorizontalAlignment.Center;
        column.VerticalAlignment = VerticalAlignment.Center;
        this.Children.Add(column);
        var updates = this.services.Updates;
        try
        {
            await updates.SearchAsync().WaitAsync(Patience, skipping.Token);

            // An update that did not work once must not restart Waygate again and again.
            if (updates.NewVersion is not { } version || version == this.services.Settings.TriedUpdate)
            {
                return;
            }

            this.status.Text = Tr($"Updating to {version}…");
            await updates.DownloadAsync(percent => this.DispatcherQueue.TryEnqueue(() => this.Show(percent)), skipping.Token);
            await this.services.ChangeAsync(s => s with { TriedUpdate = version });
            updates.Restart();
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or RuleException)
        {
            // The button for the update appears as soon as Waygate is open.
        }
    }

    private void Show(int percent)
    {
        this.progress.IsIndeterminate = false;
        this.progress.Value = percent;
    }
}
