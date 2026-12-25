using Waygate.Core.Table;

namespace Waygate.Core.Campaigns;

public static class Chronicle
{
    // Whoever plays past midnight still plays on the same evening.
    private const int DayBeginsAt = 5;
    private const string Shown = "Shown: ";
    private const string BattleBegins = "A battle begins: ";
    private const string BattleEnds = "The battle is over: ";

    public static IReadOnlyList<Evening> Of(CampaignState state, TimeZoneInfo zone, Func<LogEntry, ChronicleKind, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return
        [
            .. state.All<LogEntry>()
                .Select(e => (Entry: e, Kind: KindOf(e)))
                .Where(e => e.Kind is { } kind && filter?.Invoke(e.Entry, kind) != false)
                .OrderBy(e => e.Entry.At)
                .ThenBy(e => e.Entry.Id, StringComparer.Ordinal)
                .GroupBy(e => DayOf(e.Entry.At, zone), e => (e.Entry, e.Kind!.Value))
                .OrderByDescending(g => g.Key)
                .Select(g => new Evening(g.Key, Merge(g))),
        ];
    }

    public static ChronicleKind? KindOf(LogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Kind switch
        {
            LogKind.Story when entry.PictureId is not null => ChronicleKind.Shown,
            LogKind.Story => ChronicleKind.Told,
            LogKind.Discovery => ChronicleKind.Discovered,
            LogKind.Battle when entry.Text.StartsWith(BattleBegins, StringComparison.Ordinal) || entry.Text.StartsWith(BattleEnds, StringComparison.Ordinal) => ChronicleKind.Battle,
            LogKind.Character when entry.Text.Contains(" reaches level ", StringComparison.Ordinal) => ChronicleKind.Milestone,
            _ => null,
        };
    }

    public static string CaptionOf(LogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.PictureId is not null && entry.Text.StartsWith(Shown, StringComparison.Ordinal) ? entry.Text[Shown.Length..] : string.Empty;
    }

    // Only the beginning of a battle carries its name for this; the end repeats it.
    public static string BattleIn(LogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Text.StartsWith(BattleBegins, StringComparison.Ordinal) ? entry.Text[BattleBegins.Length..].Replace(". Roll initiative!", string.Empty, StringComparison.Ordinal) : string.Empty;
    }

    public static DateOnly DayOf(DateTimeOffset at, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).AddHours(-DayBeginsAt).DateTime);

    // A handful of discoveries in a row is one moment at the table.
    private static List<ChronicleEvent> Merge(IEnumerable<(LogEntry Entry, ChronicleKind Kind)> entries)
    {
        var events = new List<ChronicleEvent>();
        foreach (var (entry, kind) in entries)
        {
            if (kind == ChronicleKind.Discovered && events is [.., { Kind: ChronicleKind.Discovered } last])
            {
                events[^1] = last with { Entries = [.. last.Entries, entry] };
            }
            else
            {
                events.Add(new ChronicleEvent(kind, [entry]));
            }
        }

        return events;
    }
}
