using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static class WizardSpeciesReader
{
    public static Species Read(CompendiumEntry entry, UniqueIds ids)
    {
        var bonus = entry.Data.At("system", "advancement").Items().FirstOrDefault(a => a.At("type").Text() == "AbilityScoreImprovement").At("configuration");
        var fixedBonuses = new Dictionary<Ability, int>();
        foreach (var ability in Enum.GetValues<Ability>())
        {
            var key = ability.ToString()[..3].Lowered();
            if (bonus.At("fixed", key).Whole() is var amount and not 0)
            {
                fixedBonuses[ability] = amount;
            }
        }

        var outline = MarkdownOutline.Parse(entry.Body);
        var traits = outline.Find(s => s.Title.EndsWith("Traits", StringComparison.OrdinalIgnoreCase));
        var features = NamedParagraphs.Read(traits?.Lines ?? [], out _);
        var featureIds = new UniqueIds();
        return new Species
        {
            Id = ids.For(entry.Title),
            Name = entry.Title,
            Text = MarkdownSection.Joined([outline.Body, .. outline.Children.Where(c => c != traits).Select(c => $"\n### {c.Title}\n\n{c.FullText}")]),
            Speed = entry.Meta["movement_walk"] is { Length: > 0 } walk ? Facts.FirstNumber(walk, 30) : 30,
            AbilityBonuses = fixedBonuses,
            FreeBonusCount = bonus.At("points").Whole(),
            Features =
            [
                .. features.Where(f => !f.Name.StartsWith("Ability Score", StringComparison.OrdinalIgnoreCase))
                    .Select(f => FeatureActions.WithAction(new RuleFeature { Id = featureIds.For(f.Name), Name = f.Name, Text = f.Text }, [])),
            ],
        };
    }
}
