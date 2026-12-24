using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class QuickBattle
{
    public static async Task<Battle?> CreateAsync(GameContext game, string? nearId = null)
    {
        IReadOnlyList<int> levels = [.. game.Heroes.Where(h => h.Status == CharacterStatus.Approved).Select(h => h.Level).DefaultIfEmpty(1)];
        var difficulty = Difficulty.Moderate;
        var name = string.Empty;
        string[] groups = [Tr("Anything"), .. game.Pack.Creatures.Select(c => c.Category.Length > 0 ? c.Category : c.Type).Where(c => c.Length > 0).Distinct().Order(StringComparer.CurrentCulture)];
        var group = groups[0];
        var maps = game.State.All<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        var map = nearId is not null && Surroundings.Of(game.State, nearId).Maps is [var first, ..] ? first : null;
        var form = Ui.Column(14,
            Ui.Soft(levels.Count == 1 ? Tr($"One hero of level {levels[0]}.") : Tr($"{levels.Count} heroes, highest level {levels.Max()}.")),
            Ui.Input(name, t => name = t, Tr("Named after the creatures if empty"), header: Tr("Name")),
            Ui.Choice(Enum.GetValues<Difficulty>(), difficulty, d => Tr(d), d => difficulty = d, Tr("Difficulty")),
            Ui.Choice(groups, group, g => g, g => group = g, Tr("Opponents")),
            maps.Count > 0 ? Ui.Choice(maps, map, m => m.Name, m => map = m, Tr("Map"), Tr("Empty field")) : null).At(width: 360);
        if (!await Ask.ShowAsync(Tr("Quick battle"), form, Tr("Create")))
        {
            return null;
        }

        var pool = game.Pack.Creatures.Where(c => group == groups[0] || c.Category == group || c.Type == group).ToList();
        if (Compose(pool, levels, difficulty) is not { } composed)
        {
            Toaster.Fail(Tr("The rules contain no creature of this kind that can fight."));
            return null;
        }

        var battle = EncounterBuilder.Arrange(composed with
        {
            Name = name.Trim().Length > 0 ? name.Trim() : composed.Name,
            MapId = map?.Id,
            Notes = nearId is null ? string.Empty : ReferenceText.Write(game.NameOf(nearId), nearId),
        }, map);
        return (await game.SendAsync(new PutDocument(battle, string.Create(CultureInfo.InvariantCulture, $"Prepare {battle.Name}")))).IsAccepted ? battle : null;
    }

    private static Battle? Compose(List<Creature> pool, IReadOnlyList<int> levels, Difficulty difficulty)
    {
        var chosen = EncounterScaler.Suggest(pool, levels, difficulty, new CryptoDiceSource());
        if (chosen.Count > 0)
        {
            return new Battle { Name = string.Join(" & ", chosen.Select(c => c.Name).Distinct().Take(2)), Combatants = EncounterBuilder.Number(chosen.Select(c => CombatantFactory.From(c))) };
        }

        // Nothing fits as it is, so the closest creature is scaled to the party.
        if (pool.Where(c => c.Actions.Any(a => a.Damage.Count > 0)).MinBy(c => Math.Abs(c.Challenge - levels.Max())) is not { } nearest)
        {
            return null;
        }

        var lonely = new Battle { Name = nearest.Name, Combatants = [CombatantFactory.From(nearest)] };
        return lonely with { Combatants = [.. EncounterScaler.Adjust(lonely, levels, difficulty).Select(a => a.After)] };
    }
}
