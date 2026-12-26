using Microsoft.UI.Xaml.Controls.Primitives;
using Waygate.App.Services;

namespace Waygate.App.Toolkit;

// A section that rebuilds itself when, and only when, the data it depends on changed.
public sealed partial class Live : ContentControl
{
    private readonly GameContext game;
    private readonly Func<LiveKey> key;
    private readonly Func<UIElement?> render;
    private LiveKey? shown;
    private ButtonBase? touched;
    private bool isLate;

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
        this.AddHandler(PointerPressedEvent, new PointerEventHandler(this.OnPressed), true);
        this.AddHandler(PointerReleasedEvent, new PointerEventHandler(this.OnReleased), true);
        this.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(this.OnReleased), true);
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
        this.touched = null;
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

    private static ButtonBase? ButtonAt(object? source)
    {
        var element = source as DependencyObject;
        while (element is not null and not ButtonBase and not Live)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element as ButtonBase;
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e) => this.touched = ButtonAt(e.OriginalSource);

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (this.isLate)
        {
            this.isLate = false;
            this.DispatcherQueue.TryEnqueue(this.Refresh);
        }
    }

    // A button that is replaced while it is held down never reports its click.
    private void OnChanged(object? sender, EventArgs e)
    {
        if (this.touched is { IsPressed: true })
        {
            this.isLate = true;
            return;
        }

        this.Refresh();
    }
}
