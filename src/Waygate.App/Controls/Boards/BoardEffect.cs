using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed record BoardEffect(SignalKind Kind, double Start, double Length, string? SourceId, string? TargetId, string Text)
{
    public IReadOnlyList<Cell> Path { get; init; } = [];

    public int Amount { get; init; }

    public string Style { get; init; } = string.Empty;

    public bool IsSpell { get; init; }

    public bool IsCritical { get; init; }

    public double End => this.Start + this.Length;

    public double ShareAt(double now) => Math.Clamp((now - this.Start) / this.Length, 0, 1);

    public bool IsActive(double now) => now >= this.Start && now < this.End;
}
