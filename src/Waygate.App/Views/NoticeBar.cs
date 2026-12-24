using System.Diagnostics;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.App.Views;

public sealed partial class NoticeBar : UserControl
{
    private readonly Updates updates;
    private readonly Func<Action<int>, Task> update;
    private readonly HashSet<string> closed = [];
    private LiveKey? shown;

    public NoticeBar(Updates updates, Func<Action<int>, Task> update)
    {
        this.updates = updates;
        this.update = update;
        this.IsTabStop = false;
    }

    public void Show(IGameSession? session)
    {
        var version = this.updates.NewVersion is { } found && !this.closed.Contains(found) ? found : null;
        var warning = session is not null && VersionNotice.For(session) is { } text && !this.closed.Contains(text) ? text : null;
        var broken = (session as CampaignSession)?.Store.Issues.FirstOrDefault(i => !this.closed.Contains($"{i}"));
        var key = LiveKey.Of(version, warning, broken);
        if (key.Equals(this.shown))
        {
            return;
        }

        this.shown = key;
        this.Content = Ui.Column(0, version is null ? null : this.Offer(version, session), warning is null ? null : this.Line(Glyph.People, Ui.Text(Read(warning)), null, warning, session), broken is null ? null : this.Broken(broken, (CampaignSession)session!));
    }

    private Border Broken(DiskIssue issue, CampaignSession session)
    {
        var place = issue.Line is { } line ? Tr($"{issue.File}, line {line}") : issue.File;
        return this.Line(Glyph.Edit, Ui.Text($"{place}: {Read(issue.Text)}"), Ui.Button(Tr("Open the file"), () => Process.Start(new ProcessStartInfo(Path.Combine(session.Store.Path, issue.File)) { UseShellExecute = true })?.Dispose()), $"{issue}", session);
    }

    private Border Offer(string version, IGameSession? session)
    {
        var label = Ui.Text(Tr($"Waygate {version} is ready."));
        var button = Ui.Primary(Tr("Update and restart"), () => this.update(percent => this.DispatcherQueue.TryEnqueue(() => label.Text = Tr($"Downloading Waygate {version}: {percent} %"))), Glyph.Refresh);
        return this.Line(Glyph.Refresh, label, button, version, session);
    }

    private Border Line(string glyph, TextBlock label, Button? action, string id, IGameSession? session) => new()
    {
        Child = Ui.Columns("Auto,*,Auto,Auto", 12, Ui.Icon(glyph, 16, "AccentBrush"), label.Align(HorizontalAlignment.Left), action, Ui.IconButton(Glyph.Clear, Tr("Close"), () =>
        {
            this.closed.Add(id);
            this.Show(session);
        })),
        Padding = new Thickness(18, 8, 14, 8),
        Background = Ui.Brush("AccentSoftBrush"),
        BorderBrush = Ui.Brush("LineBrush"),
        BorderThickness = new Thickness(0, 0, 0, 1),
    };
}
