namespace Waygate.App.Controls.Shaping;

internal sealed record SolidReading(int Value, Vec Axis, Vec Up, IReadOnlyList<Vec> Spokes);
