using Waygate.Core.Rules;

namespace Waygate.PackImport.Pirate;

// Names and numbers the source only gives in prose or spreads over several places.
internal sealed record ClassSpec(string Heading, string SubclassHeading, string SubclassTerm, int SubclassLevel, Ability? SpellAbility)
{
    private static readonly int[] Levels = [.. Enumerable.Range(1, 20)];

    public static IReadOnlyList<ClassSpec> All { get; } =
    [
        new("Bruiser", "Brawling Styles", "Brawling style", 3, null),
        new("Chemist", "Chemist Studies", "Chemist study", 2, Ability.Wisdom),
        new("Devilforged (Potential Spoilers)", "Devilsmith Style", "Devilsmith style", 1, Ability.Charisma),
        new("Hybrid", "Hybrid Lineage", "Hybrid lineage", 1, Ability.Charisma),
        new("Marksman", "Marksman Archetypes", "Marksman archetype", 3, Ability.Wisdom),
        new("Martial Artist", "Martial Arts Schools", "Martial arts school", 3, null),
        new("Priest", "Divine Domains", "Divine domain", 1, Ability.Wisdom),
        new("Rogue", "Roguish Archetypes", "Roguish archetype", 3, null),
        new("Skald", "Skald Schools", "Skald school", 3, Ability.Charisma),
        new("Tinkerer", "Tinkerer Studies", "Tinkerer study", 2, Ability.Intelligence),
        new("Warrior", "Warrior Types", "Warrior type", 3, null),
    ];

    public string Name => this.Heading.Split(" (")[0];

    public IReadOnlyList<ResourceDefinition> Resources => this.Name switch
    {
        "Bruiser" => [Resource("Thrill of the Fight", RestKind.LongRest, l => l < 4 ? 0 : 2 + ((l - 1) / 4)), Resource("Blood for Brawn", RestKind.ShortRest, l => l < 3 ? 0 : 1)],
        "Chemist" => [Resource("Monster Mutation", RestKind.ShortRest, l => l < 2 ? 0 : 2)],
        "Priest" => [Resource("Channel Divinity", RestKind.ShortRest, l => l switch { < 2 => 0, < 6 => 1, < 18 => 2, _ => 3 })],
        "Warrior" => [Resource("Second Wind", RestKind.ShortRest, _ => 1), Resource("Action Surge", RestKind.ShortRest, l => l switch { < 2 => 0, < 17 => 1, _ => 2 }), Resource("Indomitable", RestKind.LongRest, l => l switch { < 9 => 0, < 13 => 1, < 17 => 2, _ => 3 })],
        _ => [],
    };

    private static ResourceDefinition Resource(string name, RestKind recovery, Func<int, int> amount) => new(Markup.Names.Slug(name), name, [.. Levels.Select(amount)], recovery);
}
