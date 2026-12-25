namespace Waygate.App.Views;

// Survives switching between pages, so coming back shows the same thing.
public sealed class Selection
{
    public string? EntryId { get; set; }

    public string? HeroId { get; set; }

    public string? MapId { get; set; }

    public string? BattleId { get; set; }

    public string? NoteId { get; set; }

    // The last chosen thing that lasts: a prepared battle is gone as soon as it starts.
    public string? PlaceId { get; set; }

    public string? EditedId { get; set; }

    public string Tab { get; set; } = JournalTab.Known;
}
