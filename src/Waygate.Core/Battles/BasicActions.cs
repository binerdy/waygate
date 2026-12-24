using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static class BasicActions
{
    public const string Dash = "basic-dash";
    public const string Disengage = "basic-disengage";
    public const string Dodge = "basic-dodge";
    public const string Help = "basic-help";
    public const string Hide = "basic-hide";
    public const string StandUp = "basic-stand";
    public const string BonusSuffix = "-bonus";

    public static IReadOnlyList<ActionDefinition> Standard { get; } =
    [
        Define(Dash, "Dash", "Gain extra movement equal to your speed for this turn."),
        Define(Disengage, "Disengage", "Your movement does not provoke opportunity attacks this turn."),
        Define(Dodge, "Dodge", "Attacks against you have disadvantage until your next turn."),
        Define(Help, "Help", "Aid an ally with a task or an attack. The Dungeon Master decides the effect."),
        Define(Hide, "Hide", "Try to hide. The Dungeon Master calls for a Stealth check."),
        Define(StandUp, "Stand up", "Costs half of your speed.") with { Cost = ActionCost.Free },
    ];

    public static ActionDefinition AsBonus(string id)
    {
        var action = Standard.First(a => a.Id == id);
        return action with { Id = id + BonusSuffix, Cost = ActionCost.BonusAction };
    }

    private static ActionDefinition Define(string id, string name, string text) =>
        new() { Id = id, Name = name, Text = text, IsSelfOnly = true, Automation = Automation.Full };
}
