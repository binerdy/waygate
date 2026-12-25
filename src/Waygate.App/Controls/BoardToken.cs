using Waygate.Core.Catalog;

namespace Waygate.App.Controls;

public sealed record BoardToken
{
    public required string Id { get; init; }

    public string Label { get; init; } = string.Empty;

    // An emoji for markers; empty means initials or the picture.
    public string Icon { get; init; } = string.Empty;

    public string Kind { get; init; } = string.Empty;

    public bool IsMarker { get; init; }

    public bool IsHero { get; init; }

    public string Color { get; init; } = "#2F6FB0";

    public string? PictureId { get; init; }

    public Cell Cell { get; init; }

    public int Size { get; init; } = 1;

    // 0..1; null hides the ring.
    public double? HealthShare { get; init; }

    public bool IsHidden { get; init; }

    public bool IsCurrent { get; init; }

    public bool IsTargetable { get; init; }

    public bool IsSelected { get; init; }

    public bool IsDown { get; init; }

    // Down, but neither dead nor stable.
    public bool IsDying { get; init; }

    public bool IsStable { get; init; }

    public int DeathSaveSuccesses { get; init; }

    public int DeathSaveFailures { get; init; }

    public bool IsConcentrating { get; init; }

    public IReadOnlyList<string> Conditions { get; init; } = [];
}
