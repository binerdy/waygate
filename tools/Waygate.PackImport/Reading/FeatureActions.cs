using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class FeatureActions
{
    public static RuleFeature WithAction(RuleFeature feature, IReadOnlyList<ResourceDefinition> resources)
    {
        var plain = feature.Text.Replace("*", string.Empty, StringComparison.Ordinal);
        if (Costs.InText(plain) is not { } cost || Listing().IsMatch(plain))
        {
            return feature;
        }

        var effect = EffectReader.Read(plain) with { AttackBonus = null };
        effect = cost == ActionCost.Reaction ? ReactionReader.WithDefence(effect, plain) : effect;
        effect = effect with { HasMore = true };
        var (resource, price) = Price(feature.Name, plain, resources);
        return feature with
        {
            Action = effect.ToAction(feature.Id, feature.Name, feature.Text, cost) with { ResourceId = resource, ResourceCost = price },
        };
    }

    private static (string? ResourceId, int Price) Price(string featureName, string text, IReadOnlyList<ResourceDefinition> resources)
    {
        foreach (var groups in Spending().Matches(text).Select(m => m.Groups))
        {
            var name = Names.Slug(groups["name"].Value);
            var resource = resources.FirstOrDefault(r => r.Id == name || r.Id == name + "-points" || r.Id + "s" == name || r.Id == name + "s" || r.Id.Split('-')[0] == name);
            if (resource is not null)
            {
                return (resource.Id, Math.Max(1, Names.Number(groups["count"].Value) ?? 1));
            }
        }

        return (resources.FirstOrDefault(r => featureName.StartsWith(r.Name, StringComparison.OrdinalIgnoreCase))?.Id, 1);
    }

    [GeneratedRegex(@"\b(?:spend|expend|spending|expending)s?\s+(?<count>an?|one|two|three|four|five|six|\d+)(?:\s+or more)?\s+(?<name>[a-z]+(?: [a-z]+)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Spending();

    // A feature that merely lists options has no single action to run.
    [GeneratedRegex("choose one of the following features|following (?:options|benefits and)", RegexOptions.IgnoreCase)]
    private static partial Regex Listing();
}
