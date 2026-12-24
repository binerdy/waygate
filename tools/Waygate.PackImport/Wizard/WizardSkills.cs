using Waygate.Core.Rules;

namespace Waygate.PackImport.Wizard;

internal static class WizardSkills
{
    private static readonly Dictionary<string, string> NamesByCode = new()
    {
        ["acr"] = "Acrobatics",
        ["ani"] = "Magical Creatures",
        ["arc"] = "Magical Theory",
        ["ath"] = "Athletics",
        ["dec"] = "Deception",
        ["his"] = "Muggle Studies",
        ["ins"] = "Insight",
        ["itm"] = "Intimidation",
        ["inv"] = "Investigation",
        ["med"] = "Medicine",
        ["nat"] = "Herbology",
        ["prc"] = "Perception",
        ["prf"] = "Performance",
        ["per"] = "Persuasion",
        ["ptn"] = "Potion-Making",
        ["slt"] = "Sleight of Hand",
        ["ste"] = "Stealth",
        ["sur"] = "Survival",
    };

    public static IReadOnlyList<Skill> New { get; } =
    [
        new("herbology", "Herbology", Ability.Intelligence),
        new("magical-theory", "Magical Theory", Ability.Intelligence),
        new("muggle-studies", "Muggle Studies", Ability.Intelligence),
        new("magical-creatures", "Magical Creatures", Ability.Wisdom),
        new("potion-making", "Potion-Making", Ability.Wisdom),
    ];

    public static string? NameOf(string code) => NamesByCode.GetValueOrDefault(code);
}
