using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public static class CombatantFacts
{
    public static StackPanel Build(GameContext game, Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(combatant);
        var creature = game.Pack.FindCreature(combatant.CreatureId);
        var entry = game.State.Get<CatalogEntry>(combatant.EntryId);
        string[] facts =
        [
            Tr($"Speed {combatant.Speed} ft"),
            List(Tr("Resists"), combatant.Resistances),
            List(Tr("Immune to"), [.. combatant.Immunities, .. combatant.ConditionImmunities]),
            List(Tr("Vulnerable to"), combatant.Vulnerabilities),
            creature?.SensesText is { Length: > 0 } senses ? Tr($"Senses: {Read(senses)}") : string.Empty,
        ];
        var told = entry?.Snippets.Select(s => s.Text.Trim()).Where(t => t.Length > 0).ToList() ?? [];
        return Ui.Column(8, [
            Ui.Soft(string.Join(" · ", facts.Where(f => f.Length > 0)), 12),
            .. combatant.Traits.Select(t => Part(t.Name, Read(t.Text))),
            .. combatant.Actions.Select(a => Part(Read(a.Name), $"{ActionListEditor.Summarize(a)}\n{Read(a.Text)}".Trim())),
            creature?.Text is { Length: > 0 } text ? Ui.Rich(Read(text), game.Open, 12, "TextSoftBrush") : null,
            .. told.Select(t => Ui.Rich(t, game.Open, 12)),
            entry is null ? null : Ui.Link(Tr($"Open {entry.Name}"), () => game.Open(entry.Id)),
        ]);
    }

    private static string List(string title, IReadOnlyList<string> things) => things.Count == 0 ? string.Empty : $"{title}: {string.Join(", ", things.Select(Tr))}";

    private static StackPanel Part(string name, string text) => Ui.Column(1, Ui.Text(name, 13, isBold: true), text.Length > 0 ? Ui.Soft(text, 12) : null);
}
