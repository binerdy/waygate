using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static class EncounterScaler
{
    public static IReadOnlyList<Adjustment> Adjust(Battle battle, IReadOnlyList<int> levels, Difficulty difficulty)
    {
        ArgumentNullException.ThrowIfNull(battle);
        var foes = battle.Combatants.Where(c => c.Side == Side.Foes).ToList();
        if (foes.Count == 0 || levels.Count == 0)
        {
            return [];
        }

        var ratio = (double)ChallengeTable.Budget(levels, difficulty) / foes.Sum(Experience);
        return [.. foes.Select(f => new Adjustment(f, Scale(f, ratio)))];
    }

    public static IReadOnlyList<Creature> Suggest(IReadOnlyList<Creature> creatures, IReadOnlyList<int> levels, Difficulty difficulty, IDiceSource dice)
    {
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(dice);
        var budget = ChallengeTable.Budget(levels, difficulty);
        var chosen = new List<Creature>();
        var limit = levels.DefaultIfEmpty(1).Max();
        var category = string.Empty;
        while (chosen.Count < Math.Max(2, levels.Count * 2))
        {
            var affordable = creatures
                .Where(c => c.Challenge <= limit && c.Actions.Any(a => a.Damage.Count > 0))
                .Where(c => Cost(c) <= budget && Cost(c) >= budget / 8.0)
                .Where(c => category.Length == 0 || c.Category == category)
                .ToList();
            if (affordable.Count == 0)
            {
                break;
            }

            var pick = affordable[dice.Roll(affordable.Count) - 1];
            category = pick.Category;
            chosen.Add(pick);
            budget -= Cost(pick);
        }

        return chosen;
    }

    private static int Cost(Creature creature) => Math.Max(10, creature.Experience > 0 ? creature.Experience : ChallengeTable.ExperienceFor(creature.Challenge));

    private static int Experience(Combatant combatant) => Math.Max(10, combatant.Experience > 0 ? combatant.Experience : ChallengeTable.ExperienceFor(combatant.Challenge));

    private static Combatant Scale(Combatant foe, double ratio)
    {
        var experience = Experience(foe) * ratio;
        var before = ChallengeTable.ChallengeFor(Experience(foe));
        var after = ChallengeTable.ChallengeFor(experience);
        if (Math.Abs(before - after) < 0.01)
        {
            return foe;
        }

        var hitPoints = Math.Max(1, (int)Math.Round(foe.MaxHitPoints * ExpectedHitPoints(after) / ExpectedHitPoints(before)));
        var accuracy = ExpectedAccuracy(after) - ExpectedAccuracy(before);
        var damageFactor = ExpectedDamage(after) / ExpectedDamage(before);
        return foe with
        {
            Challenge = after,
            Experience = (int)Math.Round(experience),
            MaxHitPoints = hitPoints,
            HitPoints = hitPoints,
            ArmorClass = Math.Clamp(foe.ArmorClass + (int)Math.Round(accuracy / 2.0), 8, 25),
            Actions = [.. foe.Actions.Select(a => Scale(a, accuracy, damageFactor))],
        };
    }

    private static ActionDefinition Scale(ActionDefinition action, int accuracy, double damageFactor) => action with
    {
        AttackBonus = action.AttackBonus is { } bonus ? Math.Max(1, bonus + accuracy) : null,
        Save = action.Save is { Dc: { } dc } save ? save with { Dc = Math.Clamp(dc + accuracy, 8, 30) } : action.Save,
        Damage = [.. action.Damage.Select((d, i) => i == 0 ? d with { Dice = ScaleDice(d.Dice, damageFactor) } : d)],
    };

    // Own rules of thumb: only the ratio between two challenge ratings is used, never the absolute value.
    private static double ExpectedHitPoints(double challenge) => 14 + (17 * challenge);

    private static double ExpectedDamage(double challenge) => 5 + (5.5 * challenge);

    private static int ExpectedAccuracy(double challenge) => (int)Math.Round(3 + (challenge * 0.45));

    private static string ScaleDice(string dice, double factor)
    {
        if (!DiceExpression.TryParse(dice, out var expression))
        {
            return dice;
        }

        var average = expression.Terms.Sum(t => (t.IsNegative ? -1 : 1) * t.Count * (t.Sides + 1) / 2.0);
        var scaled = expression with { Terms = [.. expression.Terms.Select(t => t with { Count = Math.Clamp((int)Math.Round(t.Count * factor), 1, 40) })] };
        var scaledAverage = scaled.Terms.Sum(t => (t.IsNegative ? -1 : 1) * t.Count * (t.Sides + 1) / 2.0);
        var modifier = (int)Math.Round(((average + expression.Modifier) * factor) - scaledAverage);
        return (scaled with { Modifier = Math.Max(modifier, scaled.Terms.Count == 0 ? 1 : 1 - scaled.Terms.Sum(t => t.Count)) }).ToString();
    }
}
