using System.Globalization;
using Waygate.App.Services;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public static class CreaturePicker
{
    public static Task<Creature?> ChooseAsync(GameContext game)
    {
        var own = game.State.All<CatalogEntry>().Where(e => e.Stats is not null).Select(e => e.Stats! with { Name = e.Name, Category = Tr("Your story") });
        IReadOnlyList<Creature> all = [.. own, .. game.Pack.Creatures.OrderBy(c => c.Name, StringComparer.CurrentCulture)];
        return SearchDialog.ChooseAsync(Tr("Choose a creature"), all, c => c.Name, c => Tr($"{c.Type} · CR {Challenge(c.Challenge)}"), Describe);
    }

    public static string Challenge(double challenge) => challenge switch
    {
        0.125 => "1/8",
        0.25 => "1/4",
        0.5 => "1/2",
        _ => challenge.ToString("0.##", CultureInfo.InvariantCulture),
    };

    public static string Describe(Creature creature) => string.Join("\n", [
        Tr($"AC {creature.ArmorClass}, {creature.HitPoints} hit points, speed {creature.Speed}"),
        .. creature.Traits.Select(t => $"{t.Name}: {t.Text}"),
        .. creature.Actions.Select(a => $"{a.Name}: {a.Text}"),
    ]);
}
