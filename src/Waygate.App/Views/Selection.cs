namespace Waygate.App.Views;

// Survives switching between pages, so coming back shows the same thing.
public sealed class Selection
{
    public string? EntryId { get; set; }

    public string? HeroId { get; set; }

    public string? MapId { get; set; }

    public string? BattleId { get; set; }
}
