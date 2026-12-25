using System.Globalization;
using Waygate.App.Toolkit;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Waygate.App.Views;

// Columns from left to right, with wires along the way that was chosen.
internal sealed partial class WayGraph : UserControl
{
    private const double Gap = 38;

    private readonly List<(int Column, WayState State, FrameworkElement Box)> boxes = [];
    private readonly List<(ScrollViewer Scroll, Grid List, FrameworkElement Chosen)> places = [];
    private readonly Canvas wires = new() { IsHitTestVisible = false };
    private readonly Grid stage = new();
    private readonly bool isCompact;

    public WayGraph(IReadOnlyList<WayColumn> columns, bool isCompact = false)
    {
        this.isCompact = isCompact;
        this.IsTabStop = false;
        var widths = string.Join(',', columns.Select(c => c.End is null ? string.Create(CultureInfo.InvariantCulture, $"{c.Share}*") : "Auto"));
        var grid = Ui.Columns(widths, Gap, columns.Select(this.Column));
        this.stage.Children.Add(this.wires);
        this.stage.Children.Add(grid);
        this.Content = this.stage;
        this.stage.SizeChanged += (_, _) => this.Draw();
        this.Loaded += (_, _) => this.DispatcherQueue.TryEnqueue(this.Arrange);
    }

    private static bool IsOn(WayState state) => state is WayState.Chosen or WayState.AlwaysOn;

    private static Path Wire(Point from, Point to, bool isOn)
    {
        var bend = Math.Max(14, (to.X - from.X) / 2);
        var figure = new PathFigure { StartPoint = from, IsClosed = false };
        figure.Segments.Add(new BezierSegment { Point1 = new Point(from.X + bend, from.Y), Point2 = new Point(to.X - bend, to.Y), Point3 = to });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return new Path { Data = geometry, Stroke = Ui.Brush(isOn ? "AccentBrush" : "LineBrush"), StrokeThickness = isOn ? 2.6 : 1.2, Opacity = isOn ? 1 : 0.7 };
    }

    private static string InkOf(WayState state) => state == WayState.Blocked ? "TextSoftBrush" : "TextBrush";

    private UIElement Column(WayColumn column, int index)
    {
        var label = Ui.Label(column.Title);
        if (column.End is { } end)
        {
            this.boxes.Add((index, WayState.Chosen, (FrameworkElement)end));
            return Ui.Rows("Auto,*", 8, label, end);
        }

        var nodes = column.Nodes.Select(this.Box).ToList();
        var perLane = (nodes.Count + column.Lanes - 1) / column.Lanes;
        this.boxes.AddRange(nodes.Take(perLane).Select((n, i) => (index, column.Nodes[i].State, (FrameworkElement)n)));
        var lanes = nodes.Chunk(Math.Max(1, perLane)).Select(l => Ui.Column(this.isCompact ? 5 : 8, l));
        var list = Ui.Columns(string.Join(',', Enumerable.Repeat("*", column.Lanes)), 8, lanes);
        list.VerticalAlignment = this.isCompact ? VerticalAlignment.Top : VerticalAlignment.Center;
        var scroll = Ui.Scroll(list);
        if (column.Nodes.Index().FirstOrDefault(n => n.Item.State == WayState.Chosen) is { Item: not null } chosen)
        {
            this.places.Add((scroll, list, nodes[chosen.Index]));
        }

        scroll.ViewChanged += (_, _) => this.Draw();
        return Ui.Rows("Auto,*", this.isCompact ? 5 : 8, label, scroll);
    }

    private Button Box(WayNode node)
    {
        var title = Ui.Text(node.Title, this.isCompact ? 13 : 15, InkOf(node.State), !this.isCompact, !this.isCompact);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var below = string.Join(" · ", new[] { node.Source, node.Detail }.Where(t => t.Length > 0));
        var badgeInk = IsOn(node.State) ? "AccentBrush" : InkOf(node.State);
        var (badgeSize, smallSize) = this.isCompact ? (13, 11) : (16, 12);
        var badge = node.Badge.Length == 0 ? null : Ui.Text(node.Badge, badgeSize, badgeInk, true, false).Align(HorizontalAlignment.Right);
        var small = below.Length == 0 ? null : Ui.Soft(below, smallSize, !this.isCompact);
        if (small is not null && this.isCompact)
        {
            small.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        UIElement content = Ui.Columns("Auto,*,Auto", 8, node.State == WayState.AlwaysOn ? Ui.Icon(Glyph.Lock, 12, "AccentBrush") : null, Ui.Column(1, title, small).Align(HorizontalAlignment.Stretch), badge);
        var button = Ui.Ghost(content, node.Tapped ?? (() => Task.CompletedTask), node.Title);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.Padding = this.isCompact ? new Thickness(10, 5, 10, 6) : new Thickness(13, 9, 13, 10);
        button.CornerRadius = new CornerRadius(this.isCompact ? 9 : 12);
        button.BorderThickness = new Thickness(IsOn(node.State) ? 2 : 1);
        button.BorderBrush = Ui.Brush(IsOn(node.State) ? "AccentBrush" : "LineBrush");
        button.Background = Ui.Brush(IsOn(node.State) ? "AccentSoftBrush" : "PanelRaisedBrush");
        button.Opacity = node.State == WayState.Blocked ? 0.6 : 1;
        button.IsHitTestVisible = node.Tapped is not null || node.Tip.Length > 0;
        if (node.Hovered is { } hovered)
        {
            button.PointerEntered += (_, _) => hovered(true);
            button.PointerExited += (_, _) => hovered(false);
        }

        return node.Tip.Length > 0 ? button.Tip(node.Tip) : button;
    }

    private Rect? PlaceOf(FrameworkElement box)
    {
        if (box.ActualWidth <= 0 || box.XamlRoot is null)
        {
            return null;
        }

        return box.TransformToVisual(this.stage).TransformBounds(new Rect(0, 0, box.ActualWidth, box.ActualHeight));
    }

    // Every choice draws the graph anew, so what was chosen further down has to be brought back.
    private void Arrange()
    {
        foreach (var (scroll, list, chosen) in this.places)
        {
            var bottom = chosen.TransformToVisual(list).TransformPoint(new Point(0, chosen.ActualHeight)).Y;
            if (bottom > scroll.ViewportHeight)
            {
                scroll.ChangeView(null, bottom - (scroll.ViewportHeight / 2), null, true);
            }
        }

        this.Draw();
    }

    private void Draw()
    {
        this.wires.Children.Clear();
        this.stage.Clip = new RectangleGeometry { Rect = new Rect(0, 0, this.stage.ActualWidth, this.stage.ActualHeight) };
        var shown = this.boxes.Select(b => (b.Column, b.State, Place: this.PlaceOf(b.Box))).Where(b => b.Place is { } p && p.Bottom > 0 && p.Top < this.stage.ActualHeight).ToList();
        var last = shown.Select(p => p.Column).DefaultIfEmpty(0).Max();
        for (var column = 0; column < last; column++)
        {
            var from = shown.Where(p => p.Column <= column && IsOn(p.State)).GroupBy(p => p.Column).OrderByDescending(g => g.Key).FirstOrDefault()?.ToList() ?? [];
            foreach (var start in from)
            {
                foreach (var end in shown.Where(p => p.Column == column + 1 && p.State != WayState.Blocked).OrderBy(p => IsOn(p.State)))
                {
                    var (a, b) = (start.Place!.Value, end.Place!.Value);
                    this.wires.Children.Add(Wire(new Point(a.Right, a.Top + (a.Height / 2)), new Point(b.Left, b.Top + (b.Height / 2)), IsOn(end.State)));
                }
            }
        }
    }
}
