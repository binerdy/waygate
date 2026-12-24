using System.Text.Json;
using System.Text.RegularExpressions;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static partial class FoundryRolls
{
    // The printed text wins; the structured data only fills what the text leaves out.
    public static Effect Completed(Effect effect, JsonElement system, AbilityScores? abilities, int proficiency)
    {
        var result = effect;
        var type = system.At("actionType").Text();
        var ability = AbilityOf(system, type);
        var modifier = abilities?.Modifier(ability) ?? 0;
        if (!result.IsAttack && result.Save is null && type is "mwak" or "rwak" or "msak" or "rsak")
        {
            var extra = Names.Number(system.At("attackBonus").Text()) ?? 0;
            result = result with
            {
                IsAttack = true,
                AttackBonus = abilities is null ? null : modifier + proficiency + extra,
                IsRanged = type is "rwak" or "rsak",
                ReachFeet = type is "mwak" or "msak" ? Math.Max(5, system.At("range", "value").Whole(5)) : null,
                RangeFeet = system.At("range", "value").Whole(30),
                LongRangeFeet = system.At("range", "long").Whole() is > 0 and var far ? far : null,
            };
        }

        if (result is { Save: null, IsAttack: false } && Abilities.Parse(system.At("save", "ability").Text()) is { } saveAbility)
        {
            result = result with { Save = new SaveRequirement(saveAbility, SaveDc(system, abilities, proficiency)) };
        }

        if (result.Save is { Dc: null } save && abilities is not null)
        {
            result = result with { Save = save with { Dc = SaveDc(system, abilities, proficiency) } };
        }

        if (result is { Damage.Count: 0, Healing: null } && type is not ("heal" or "util" or "") && (abilities is not null || !effect.HasMore))
        {
            result = result with { Damage = Damage(system, abilities is null ? null : modifier, proficiency) };
        }

        return result.Area is null && !result.IsAttack && Area(system) is { } area ? result with { Area = area } : result;
    }

    public static ActionArea? Area(JsonElement system)
    {
        var feet = system.At("target", "value").Whole();
        AreaShape? shape = system.At("target", "type").Text() switch
        {
            "cone" => AreaShape.Cone,
            "cube" or "square" => AreaShape.Cube,
            "line" or "wall" => AreaShape.Line,
            "sphere" or "radius" or "cylinder" => AreaShape.Sphere,
            _ => null,
        };
        return shape is { } known && feet > 0 ? new ActionArea(known, feet) : null;
    }

    private static int? SaveDc(JsonElement system, AbilityScores? abilities, int proficiency)
    {
        if (abilities is null)
        {
            return null;
        }

        var printed = system.At("save", "dc").Whole();
        var scaling = Abilities.Parse(system.At("save", "scaling").Text()) ?? Ability.Constitution;
        return printed > 0 ? printed : 8 + proficiency + abilities.Modifier(scaling);
    }

    private static Ability AbilityOf(JsonElement system, string type) =>
        Abilities.Parse(system.At("ability").Text()) ?? (type == "rwak" ? Ability.Dexterity : Ability.Strength);

    private static List<DamagePart> Damage(JsonElement system, int? modifier, int proficiency)
    {
        var parts = new List<DamagePart>();
        foreach (var part in system.At("damage", "parts").Items().Where(p => p.ValueKind == JsonValueKind.Array && p.GetArrayLength() > 1))
        {
            var formula = modifier is null ? WithoutModifier().Replace(part[0].Text(), string.Empty) : part[0].Text();
            var dice = DamageReader.Compact(FoundryFormula.Resolved(formula, modifier ?? 0, proficiency));
            if (DiceExpression.TryParse(dice, out _) && dice != "0")
            {
                parts.Add(new DamagePart(dice, part[1].Text().Lowered()));
            }
        }

        return parts;
    }

    [GeneratedRegex(@"\s*\+?\s*@mod")]
    private static partial Regex WithoutModifier();
}
