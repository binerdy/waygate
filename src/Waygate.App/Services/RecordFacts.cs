using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.App.Services;

// Turns what the table went through on one evening into sentences to write a record from.
internal static class RecordFacts
{
    public static string Of(GameContext game, DateOnly day, bool includesPrivate)
    {
        var evening = Chronicle.Of(game.State, TimeZoneInfo.Local, (e, _) => includesPrivate || IsForAll(game, e)).FirstOrDefault(e => e.Day == day);
        var lines = (evening?.Events ?? []).Select(e => Sentence(game, e)).Where(t => t.Length > 0);
        return string.Join("\n\n", lines);
    }

    // Rolls are too much for a record, but a writer may want to know what succeeded.
    public static string Rolls(GameContext game, DateOnly day) => string.Join('\n', game.State.All<LogEntry>()
        .Where(e => e is { Kind: LogKind.Check, IsForEveryone: true } && Chronicle.DayOf(e.At, TimeZoneInfo.Local) == day)
        .OrderBy(e => e.At)
        .Select(e => Read(e.Text)));

    public static bool HasPrivate(GameContext game, DateOnly day) =>
        Chronicle.Of(game.State, TimeZoneInfo.Local, (e, _) => !IsForAll(game, e)).Any(e => e.Day == day);

    private static bool IsForAll(GameContext game, LogEntry entry)
    {
        var seated = game.State.All<Character>().Where(c => c is { IsActive: true, MemberId: not null }).Select(c => c.Id).ToList();
        return entry.IsForEveryone || (seated.Count > 0 && seated.TrueForAll(entry.CharacterIds.Contains));
    }

    private static string Sentence(GameContext game, ChronicleEvent moment)
    {
        var first = moment.First;
        return moment.Kind switch
        {
            ChronicleKind.Shown => Chronicle.CaptionOf(first) is { Length: > 0 } caption ? Tr($"The heroes see: {caption}") : string.Empty,
            ChronicleKind.Discovered => Discovered(game, moment),
            ChronicleKind.Battle => Fight(game, Chronicle.BattleIn(first)),
            ChronicleKind.Told => first.Text,
            _ => Read(first.Text),
        };
    }

    private static string Fight(GameContext game, string name)
    {
        if (name.Length == 0)
        {
            return string.Empty;
        }

        var foes = game.State.All<Battle>().LastOrDefault(b => b.Name == name && b.Status != BattleStatus.Prepared)?.Combatants.Where(c => c is { CharacterId: null, IsHidden: false }).ToList() ?? [];
        var beaten = foes.FindAll(f => f.IsDead || f.IsDown);
        var against = foes.Count == 0 ? Tr($"There is a fight: {name}.") : Tr($"There is a fight: {name}, against {Names(game, foes)}.");
        return beaten.Count == 0 ? against : $"{against} {Tr($"Beaten: {Names(game, beaten)}.")}";
    }

    private static string Names(GameContext game, IEnumerable<Combatant> combatants) => string.Join(", ", combatants
        .GroupBy(c => c.EntryId ?? c.Name)
        .Select(g => (Name: game.State.Get<CatalogEntry>(g.Key) is { } entry ? ReferenceText.Write(entry.Name, entry.Id) : g.First().Name, Count: g.Count()))
        .Select(g => g.Count > 1 ? $"{g.Count} × {g.Name}" : g.Name));

    private static string Discovered(GameContext game, ChronicleEvent moment)
    {
        var found = moment.Entries.Select(e => game.State.Get<CatalogEntry>(e.EntryId)).OfType<CatalogEntry>().DistinctBy(e => e.Id).Select(e => ReferenceText.Write(e.Name, e.Id)).ToList();
        return found.Count == 0 ? string.Empty : Tr($"The heroes learn about {string.Join(", ", found)}.");
    }
}
