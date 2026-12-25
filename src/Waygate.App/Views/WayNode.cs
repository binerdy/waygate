namespace Waygate.App.Views;

internal sealed record WayNode(string Title)
{
    public string Detail { get; init; } = string.Empty;

    // Class, feat, item or whatever else it comes from.
    public string Source { get; init; } = string.Empty;

    public string Badge { get; init; } = string.Empty;

    public string Tip { get; init; } = string.Empty;

    public WayState State { get; init; }

    public Action<bool>? Hovered { get; init; }

    public Func<Task>? Tapped { get; init; }
}
