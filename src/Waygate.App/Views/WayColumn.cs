namespace Waygate.App.Views;

internal sealed record WayColumn(string Title, IReadOnlyList<WayNode> Nodes)
{
    public double Share { get; init; } = 1;

    // Long lists stand side by side instead of scrolling out of sight.
    public int Lanes { get; init; } = 1;

    // Shown instead of nodes, such as the die at the end.
    public UIElement? End { get; init; }
}
