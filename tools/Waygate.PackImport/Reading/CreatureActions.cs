using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class CreatureActions
{
    public static Creature Apply(Creature creature, IEnumerable<CreatureEntry> entries, Func<CreatureEntry, Effect, Effect>? completed = null)
    {
        var ids = new UniqueIds();
        var traits = new List<RuleFeature>();
        var actions = new List<ActionDefinition>();
        var attacks = 1;
        foreach (var entry in entries)
        {
            if (entry.Name.StartsWith("Multiattack", StringComparison.OrdinalIgnoreCase))
            {
                attacks = Math.Max(attacks, MultiattackReader.Count(entry.Text));
                traits.Add(new RuleFeature { Id = ids.For(entry.Name), Name = entry.Name, Text = entry.Text });
            }
            else if (entry.Cost is { } cost)
            {
                actions.AddRange(Actions(entry, cost, ids, completed));
            }
            else
            {
                traits.Add(new RuleFeature { Id = ids.For(entry.Name), Name = entry.Name, Text = entry.Text });
            }
        }

        return creature with { AttacksPerAction = attacks, Traits = traits, Actions = [.. actions.Select(a => FollowReference(a, actions))] };
    }

    private static IEnumerable<ActionDefinition> Actions(CreatureEntry entry, ActionCost cost, UniqueIds ids, Func<CreatureEntry, Effect, Effect>? completed)
    {
        var name = entry.IsLegendary && !entry.Name.Contains("Legendary", StringComparison.OrdinalIgnoreCase) ? $"{entry.Name} (Legendary)" : entry.Name;
        var effect = EffectReader.Read(entry.Text);
        effect = completed?.Invoke(entry, effect) ?? effect;
        effect = cost == ActionCost.Reaction ? ReactionReader.WithDefence(effect, entry.Text) : effect;
        if (effect.Save is { Dc: null } or { Dc: < 1 })
        {
            effect = effect with { HasMore = true };
        }

        yield return effect.ToAction(ids.For(name), name, entry.Text, cost);
        if (effect is { IsAttack: true, IsRanged: false, ReachFeet: not null, RangeFeet: not null } && MeleeOrRanged().IsMatch(entry.Text))
        {
            var thrown = $"{name} (thrown)";
            yield return (effect with { IsRanged = true }).ToAction(ids.For(thrown), thrown, entry.Text, cost);
        }
    }

    // "The dragon makes one tail attack" runs the tail attack.
    private static ActionDefinition FollowReference(ActionDefinition action, List<ActionDefinition> actions)
    {
        if (action.IsAttack || action.Damage.Count > 0 || Reference().Match(action.Text) is not { Success: true } match)
        {
            return action;
        }

        var name = match.Groups["name"].Value.Trim();
        var target = actions.FirstOrDefault(a => a.Id != action.Id && a.Automation != Automation.Text && a.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
        if (target is null || (action.Conditions.Count > 0 && !target.IsAttack))
        {
            return action;
        }

        return target with { Save = action.Conditions.Count > 0 ? action.Save : target.Save, Conditions = action.Conditions.Count > 0 ? action.Conditions : target.Conditions, Id = action.Id, Name = action.Name, Text = $"{action.Text}\n\n{target.Text}", Cost = action.Cost };
    }

    [GeneratedRegex(@"melee or ranged", RegexOptions.IgnoreCase)]
    private static partial Regex MeleeOrRanged();

    [GeneratedRegex(@"^\W*(?:the [\w' -]{1,40}?|it|you)\s+(?:makes?|uses?)\s+(?:an?|one|its)\s+(?:attack with its\s+)?(?<name>[\w'-]+(?: [\w'-]+)??)(?: att?ack| attempt|\.|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Reference();
}
