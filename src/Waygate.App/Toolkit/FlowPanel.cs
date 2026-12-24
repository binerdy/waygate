using Windows.Foundation;

namespace Waygate.App.Toolkit;

public sealed partial class FlowPanel : Panel
{
    public double Spacing { get; init; } = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in this.Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return this.Place(availableSize.Width, false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        this.Place(finalSize.Width, true);
        return finalSize;
    }

    private Size Place(double width, bool arranges)
    {
        double x = 0, y = 0, line = 0, widest = 0;
        foreach (var child in this.Children.Where(c => c.Visibility == Visibility.Visible))
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > width + 0.5)
            {
                x = 0;
                y += line + this.Spacing;
                line = 0;
            }

            if (arranges)
            {
                child.Arrange(new Rect(x, y, size.Width, size.Height));
            }

            x += size.Width + this.Spacing;
            line = Math.Max(line, size.Height);
            widest = Math.Max(widest, x - this.Spacing);
        }

        return new Size(widest, y + line);
    }
}
