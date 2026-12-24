using System.Text.Json.Serialization;

namespace Waygate.Core.Rules;

public sealed record AbilityScores(int Strength = 10, int Dexterity = 10, int Constitution = 10, int Intelligence = 10, int Wisdom = 10, int Charisma = 10)
{
    [JsonIgnore]
    public int this[Ability ability] => ability switch
    {
        Ability.Strength => this.Strength,
        Ability.Dexterity => this.Dexterity,
        Ability.Constitution => this.Constitution,
        Ability.Intelligence => this.Intelligence,
        Ability.Wisdom => this.Wisdom,
        _ => this.Charisma,
    };

    public static int ModifierFor(int score) => (int)Math.Floor((score - 10) / 2.0);

    public int Modifier(Ability ability) => ModifierFor(this[ability]);

    public AbilityScores With(Ability ability, int score) => ability switch
    {
        Ability.Strength => this with { Strength = score },
        Ability.Dexterity => this with { Dexterity = score },
        Ability.Constitution => this with { Constitution = score },
        Ability.Intelligence => this with { Intelligence = score },
        Ability.Wisdom => this with { Wisdom = score },
        _ => this with { Charisma = score },
    };

    public AbilityScores Add(Ability ability, int amount) => this.With(ability, this[ability] + amount);
}
