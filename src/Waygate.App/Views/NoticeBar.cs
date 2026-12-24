using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Infrastructure.Sessions;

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
        var key = LiveKey.Of(version, warning);
        if (key.Equals(this.shown))
        {
            return;
        }

        this.shown = key;
        this.Content = Ui.Column(0, version is null ? null : this.Offer(version, session), warning is null ? null : this.Line(Glyph.People, Ui.Text(warning), null, warning, session));
    }

    private Border Offer(string version, IGameSession? session)
    {
        var label = Ui.Text($"Waygate {version} is ready.");
        var button = Ui.Primary("Update and restart", () => this.update(percent => this.DispatcherQueue.TryEnqueue(() => label.Text = $"Downloading Waygate {version}: {percent} %")), Glyph.Refresh);
        return this.Line(Glyph.Refresh, label, button, version, session);
    }

    private Border Line(string glyph, TextBlock label, Button? action, string id, IGameSession? session) => new()
    {
        Child = Ui.Columns("Auto,*,Auto,Auto", 12, Ui.Icon(glyph, 16, "AccentBrush"), label.Align(HorizontalAlignment.Left), action, Ui.IconButton(Glyph.Clear, "Close", () =>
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
