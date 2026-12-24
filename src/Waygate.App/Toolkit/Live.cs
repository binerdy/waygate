using Waygate.App.Services;

namespace Waygate.App.Toolkit;

// A section that rebuilds itself when, and only when, the data it depends on changed.
public sealed partial class Live : ContentControl
{
    private readonly GameContext game;
    private readonly Func<LiveKey> key;
    private readonly Func<UIElement?> render;
    private LiveKey? shown;

    public Live(GameContext game, Func<LiveKey> key, Func<UIElement?> render)
    {
        this.game = game;
        this.key = key;
        this.render = render;
        this.IsTabStop = false;
        this.HorizontalAlignment = HorizontalAlignment.Stretch;
        this.VerticalAlignment = VerticalAlignment.Stretch;
        this.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        this.VerticalContentAlignment = VerticalAlignment.Stretch;
        this.Loaded += (_, _) =>
        {
            this.game.Changed -= this.OnChanged;
            this.game.Changed += this.OnChanged;
            this.Refresh();
        };
        this.Unloaded += (_, _) => this.game.Changed -= this.OnChanged;
        this.Refresh();
    }

    public void Refresh()
    {
        var current = this.key();
        if (current.Equals(this.shown))
        {
            return;
        }

        this.shown = current;
        var position = (this.Content as ScrollViewer)?.VerticalOffset ?? 0;
        var next = this.render();
        this.Content = next;
        if (position > 0 && next is ScrollViewer scroll)
        {
            KeepPosition(scroll, position);
        }
    }

    private static void KeepPosition(ScrollViewer scroll, double position)
    {
        void Restore(object? sender, object e)
        {
            if (scroll.ScrollableHeight > 0)
            {
                scroll.LayoutUpdated -= Restore;
                scroll.ChangeView(null, position, null, true);
            }
        }

        scroll.LayoutUpdated += Restore;
    }

    private void OnChanged(object? sender, EventArgs e) => this.Refresh();
}
