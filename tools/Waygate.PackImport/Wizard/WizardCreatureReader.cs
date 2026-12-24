using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardCreatureReader
{
    private static readonly string[] OtherMovement = ["climb", "swim", "fly", "burrow"];

    private static readonly string[] KnownSenses = ["darkvision", "blindsight", "tremorsense", "truesight"];

    private static readonly string[] AbilityKeys = ["str", "dex", "con", "int", "wis", "cha"];

    public static Creature Read(CompendiumEntry entry, string category, UniqueIds ids, int? proficiency = null, int? armorClass = null)
    {
        var system = entry.Data.At("system");
        var challenge = system.At("details", "cr").Number();
        var bonus = proficiency ?? (2 + (int)Math.Max(0, Math.Ceiling(challenge / 4) - 1));
        var scores = Facts.Scores([.. AbilityKeys.Select(k => system.At("abilities", k, "value").Whole(10))]);
        var movement = Movement(system.At("attributes", "movement"));
        var creature = new Creature
        {
            Id = ids.For(entry.Title),
            Name = entry.Title,
            Category = category,
            Text = proficiency is { } fixedBonus ? $"{entry.Body}\n\nAll values are for a proficiency bonus of {fixedBonus.ToString(CultureInfo.InvariantCulture)}; the form grows with its wizard.".Trim() : entry.Body,
            Size = SizeName(system.At("traits", "size").Text()),
            Type = system.At("details", "type", "value").Text() is { Length: > 0 } type && type != "custom" ? type : system.At("details", "type", "custom").Text(),
            Alignment = system.At("details", "alignment").Text(),
            ArmorClass = armorClass ?? system.At("attributes", "ac", "flat").Whole(10),
            HitPoints = Math.Max(1, system.At("attributes", "hp", "max").Whole(1)),
            HitDice = Facts.Dice(system.At("attributes", "hp", "formula").Text()) ?? Math.Max(1, system.At("attributes", "hp", "max").Whole(1)).ToString(CultureInfo.InvariantCulture),
            Speed = system.At("attributes", "movement", "walk").Whole(),
            SpeedText = movement,
            Abilities = scores,
            SkillsText = Skills(system, scores, bonus),
            SensesText = Senses(system.At("attributes", "senses")),
            LanguagesText = Listed(system.At("traits", "languages")),
            Resistances = Types(system.At("traits", "dr", "value")),
            Vulnerabilities = Types(system.At("traits", "dv", "value")),
            Immunities = Types(system.At("traits", "di", "value")),
            ConditionImmunities = Types(system.At("traits", "ci", "value")),
            Challenge = challenge,
            Experience = Facts.Experience(challenge, system.At("details", "xp", "value").Whole()),
        };
        var parts = entry.Data.At("items").Items().Select(i => (Entry: Entry(i, bonus), Data: i.At("system"))).ToList();
        return CreatureActions.Apply(creature, parts.Select(p => p.Entry), (e, effect) => FoundryRolls.Completed(effect, parts.First(p => ReferenceEquals(p.Entry, e)).Data, scores, bonus));
    }

    private static CreatureEntry Entry(JsonElement item, int proficiency)
    {
        var html = item.At("system", "description", "value").Text();
        var secret = Secret().Match(html);
        var secretText = secret.Success ? WikiText.FromHtml(secret.Groups["text"].Value) : string.Empty;
        var text = secretText.Length > 0 ? secretText : WikiText.FromHtml(html);
        var name = HomebreweryText.Plain(item.At("name").Text());
        ActionCost? cost = item.At("system", "activation", "type").Text() switch
        {
            "action" => ActionCost.Action,
            "bonus" => ActionCost.BonusAction,
            "reaction" => ActionCost.Reaction,
            "legendary" => ActionCost.Free,
            _ => null,
        };
        var recharge = item.At("system", "recharge", "value").Whole();
        if (recharge > 0 && !name.Contains("Recharge", StringComparison.OrdinalIgnoreCase))
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{name} (Recharge {recharge}{(recharge < 6 ? "-6" : string.Empty)})");
        }

        return new CreatureEntry(name, FoundryFormula.WithProficiency(PrototypeName().Replace(text, "${name}"), proficiency), cost, cost == ActionCost.Free);
    }

    private static string SizeName(string code) => code switch
    {
        "tiny" => "Tiny",
        "sm" or "small" => "Small",
        "lg" or "large" => "Large",
        "huge" => "Huge",
        "grg" or "gargantuan" => "Gargantuan",
        _ => "Medium",
    };

    private static string Movement(JsonElement movement)
    {
        var parts = new List<string> { $"{movement.At("walk").Whole().ToString(CultureInfo.InvariantCulture)} ft." };
        parts.AddRange(OtherMovement.Where(k => movement.At(k).Whole() > 0).Select(k => $"{k} {movement.At(k).Text()} ft."));
        return string.Join(", ", parts) + (movement.At("hover").ValueKind == JsonValueKind.True ? " (hover)" : string.Empty);
    }

    private static string Senses(JsonElement senses)
    {
        var parts = KnownSenses.Where(k => senses.At(k).Whole() > 0).Select(k => $"{k} {senses.At(k).Text()} ft.").ToList();
        if (senses.At("special").Text() is { Length: > 0 } special)
        {
            parts.Add(special);
        }

        return string.Join(", ", parts);
    }

    private static string Skills(JsonElement system, AbilityScores scores, int proficiency)
    {
        var known = system.At("skills");
        if (known.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        var parts = known.EnumerateObject()
            .Select(s => (s.Value, Name: WizardSkills.NameOf(s.Name)))
            .Where(s => s.Value.At("value").Number() > 0 && s.Name is not null)
            .Select(s => (s.Name, Bonus: scores.Modifier(Abilities.Parse(s.Value.At("ability").Text()) ?? Ability.Wisdom) + (int)(s.Value.At("value").Number() * proficiency)));
        return string.Join(", ", parts.Select(p => $"{p.Name} {p.Bonus.ToString("+0;-0;+0", CultureInfo.InvariantCulture)}"));
    }

    private static string Listed(JsonElement languages) => string.Join(", ", languages.At("value").Items().Select(l => Names.Capitalized(l.Text())).Append(languages.At("custom").Text()).Where(l => l.Length > 0));

    private static IReadOnlyList<string> Types(JsonElement values) =>
    [
        .. values.Items().SelectMany(v => v.Text() == "physical" ? ["bludgeoning", "piercing", "slashing"] : new[] { v.Text().Lowered() }).Where(v => v.Length > 0).Distinct(),
    ];

    [GeneratedRegex(@"\{(?<name>[^{}]+)\}")]
    private static partial Regex PrototypeName();

    [GeneratedRegex("""<section[^>]*class="secret"[^>]*>(?<text>.*?)</section>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Secret();
}
