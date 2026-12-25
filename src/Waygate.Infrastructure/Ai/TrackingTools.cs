using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Ai;

internal sealed class TrackingTools(PlayerDesk desk)
{
    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ProposeValues, "propose_values", "Suggests new values for what the player tracks during play: hit points, temporary hit points, spell slots, uses of features, conditions, hit dice. Give only what changes. Nothing changes until the player accepts it."),
        ToolFactory.Create(this.ProposeRoll, "propose_roll", "Suggests a free roll of the dice. Which checks are needed is decided by the Dungeon Master; use propose_check for those. Nothing is rolled until the player accepts it."),
        ToolFactory.Create(this.ProposeHandOver, "propose_hand_over", "Suggests giving something the hero carries to another hero. Nothing happens until the player accepts it."),
        ToolFactory.Create(this.ProposeLook, "propose_look", "Suggests other dice or another picture for the player's seat at the table. Nothing changes until the player accepts it."),
    ];

    private static string Amount(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static IEnumerable<HeroDifference> Compare(Character before, TrackCharacter after, CharacterSheet sheet)
    {
        (string Field, int Before, int? After)[] numbers =
        [
            ("Hit points", before.HitPoints, after.HitPoints),
            ("Temporary hit points", before.TemporaryHitPoints, after.TemporaryHitPoints),
            ("Hit dice used", before.HitDiceUsed, after.HitDiceUsed),
        ];
        foreach (var (field, old, changed) in numbers.Where(n => n.After is not null && n.After != n.Before))
        {
            yield return new HeroDifference(field, Amount(old), Amount(changed!.Value), [], []);
        }

        if (after.SlotsUsed is { } slots)
        {
            yield return new HeroDifference("Spell slots used", string.Join(", ", before.SlotsUsed), string.Join(", ", slots), [], []);
        }

        foreach (var (id, used) in after.ResourcesUsed ?? new Dictionary<string, int>())
        {
            var resource = sheet.Resources.First(r => r.Id == id);
            if (resource.Used != used)
            {
                yield return new HeroDifference(resource.Name, Amount(resource.Used), Amount(used), [], []);
            }
        }

        if (after.Conditions is { } conditions)
        {
            yield return new HeroDifference("Conditions", string.Empty, string.Empty, [.. conditions.Except(before.Conditions)], [.. before.Conditions.Except(conditions)]);
        }
    }

    private static Dictionary<string, int> Used(Character hero, CharacterSheet sheet, string wanted, int used)
    {
        var resource = sheet.Resources.FirstOrDefault(r => PlayerDesk.IsCalled(wanted, r.Id, r.Name)) ?? throw PlayerDesk.No($"There is no \"{wanted}\". Possible: {string.Join(", ", sheet.Resources.Select(r => r.Name))}.");
        return new Dictionary<string, int>(hero.ResourcesUsed) { [resource.Id] = Math.Clamp(used, 0, resource.Maximum) };
    }

    private string ProposeValues(
        [Description("Hit points afterwards.")] int? hitPoints = null,
        [Description("Temporary hit points afterwards.")] int? temporaryHitPoints = null,
        [Description("Spell slots used up, one number per spell level starting with level 1, complete list.")] IReadOnlyList<int>? slotsUsed = null,
        [Description("Name of a feature with a number of uses.")] string? resource = null,
        [Description("How many uses of that feature are used up afterwards.")] int resourceUsed = 0,
        [Description("All conditions the hero has afterwards, such as poisoned. An empty list ends them all.")] IReadOnlyList<string>? conditions = null,
        [Description("Hit dice used up afterwards.")] int? hitDiceUsed = null,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var known = desk.Hero(hero);
        var sheet = new CharacterSheet(known, desk.Session.Pack);
        var change = new TrackCharacter(known.Id)
        {
            HitPoints = hitPoints,
            TemporaryHitPoints = temporaryHitPoints,
            SlotsUsed = slotsUsed,
            ResourcesUsed = resource is null ? null : Used(known, sheet, resource, resourceUsed),
            Conditions = conditions is null ? null : [.. conditions.Select(this.Condition).Distinct()],
            HitDiceUsed = hitDiceUsed,
        };
        var differences = Compare(known, change, sheet).ToList();
        return differences.Count == 0
            ? throw PlayerDesk.No("nothing would change.")
            : desk.Suggest($"{known.Name}: new values", [change], reason, changes: differences);
    });

    private string Condition(string wanted) => desk.Session.Pack.Conditions.FirstOrDefault(c => PlayerDesk.IsCalled(wanted, c.Id, c.Name))?.Id ?? wanted.Trim();

    private string ProposeRoll(
        [Description("The dice, for example 1d20+5 or 2d6.")] string dice,
        [Description("What it is for, a few words.")] string label = "",
        [Description("Normal, Advantage or Disadvantage.")] RollMode mode = RollMode.Normal,
        [Description("True when only the player and the Dungeon Master should see the result.")] bool isSecret = false,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var known = desk.Hero(hero);
        List<SuggestionDetail> about = [];
        if (label.Trim().Length > 0)
        {
            about.Add(new SuggestionDetail("What for", label.Trim()));
        }

        if (mode != RollMode.Normal)
        {
            about.Add(new SuggestionDetail("Dice", mode.ToString()));
        }

        var roll = new RollDice(dice, PlayerDesk.Limit(label, 80), known.Id, isSecret, mode);
        return isSecret ? desk.Suggest($"{known.Name}: roll {dice} in secret", [roll], reason, about) : desk.Suggest($"{known.Name}: roll {dice}", [roll], reason, about);
    });

    private string ProposeHandOver(
        [Description("Name of the thing.")] string item,
        [Description("Name of the hero who gets it.")] string to,
        [Description("How many.")] int quantity = 1,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero who gives it, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var giver = desk.Hero(hero);
        var pack = desk.Session.Pack;
        var given = giver.Inventory.FirstOrDefault(i => PlayerDesk.IsCalled(item, i.Id, pack.NameOf(i))) ?? throw PlayerDesk.No($"{giver.Name} does not carry \"{item}\".");
        var receiver = desk.State.All<Character>().FirstOrDefault(c => c.IsActive && c.Id != giver.Id && PlayerDesk.IsCalled(to, c.Id, c.Name)) ?? throw PlayerDesk.No($"There is no other hero \"{to}\".");
        var amount = Math.Clamp(quantity, 1, Math.Max(1, given.Quantity));
        var things = amount == 1 ? pack.NameOf(given) : string.Create(CultureInfo.InvariantCulture, $"{amount} × {pack.NameOf(given)}");
        return desk.Suggest($"{giver.Name} gives {receiver.Name}: {things}.", [new HandOver(receiver.Id, given with { Quantity = amount }, giver.Id)], reason);
    });

    private string ProposeLook(
        [Description("Name of the dice, from list_hero_options with Dice.")] string? dice = null,
        [Description("Name or id of a picture from list_hero_options with Pictures, or \"hero\" to show the portrait of the hero.")] string? picture = null,
        [Description("One sentence for the player.")] string? reason = null) => PlayerDesk.Answer(() =>
    {
        List<Command> commands = [];
        List<SuggestionDetail> changes = [];
        if (dice is not null)
        {
            var skin = DiceSkin.All.FirstOrDefault(s => PlayerDesk.IsCalled(dice, s.Id, s.Name)) ?? throw PlayerDesk.No($"Possible dice: {string.Join(", ", DiceSkin.All.Select(s => s.Name))}.");
            commands.Add(new ChooseDiceSkin(skin.Id));
            changes.Add(new SuggestionDetail("Dice", skin.Name));
        }

        if (picture is not null)
        {
            var chosen = picture.Trim().Equals("hero", StringComparison.OrdinalIgnoreCase) ? null : desk.Picture(picture);
            commands.Add(new ChooseAvatar(chosen?.Id));
            changes.Add(new SuggestionDetail("Picture", chosen?.Name ?? desk.Hero(null).Name));
        }

        return commands.Count == 0 ? throw PlayerDesk.No("say which dice or which picture.") : desk.Suggest("Your seat at the table", commands, reason, changes);
    });
}
