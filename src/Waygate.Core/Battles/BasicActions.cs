using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static class BasicActions
{
    public const string Dash = "basic-dash";
    public const string Disengage = "basic-disengage";
    public const string Dodge = "basic-dodge";
    public const string Help = "basic-help";
    public const string Hide = "basic-hide";
    public const string Grapple = "basic-grapple";
    public const string Trip = "basic-trip";
    public const string Push = "basic-push";
    public const string BreakFree = "basic-break-free";
    public const string Stabilize = "basic-stabilize";
    public const string Ready = "basic-ready";
    public const string UseObject = "basic-object";
    public const string Improvise = "basic-improvise";
    public const string StandUp = "basic-stand";
    public const string Opportunity = "basic-opportunity";
    public const string BonusSuffix = "-bonus";
    public const string Hidden = "hidden";

    private static readonly string[] Contests = [Grapple, Trip, Push];

    public static IReadOnlyList<ActionDefinition> Standard { get; } =
    [
        Define(Dash, "Dash", "Gain extra movement equal to your speed for this turn."),
        Define(Disengage, "Disengage", "Your movement does not provoke opportunity attacks this turn."),
        Define(Dodge, "Dodge", "Attacks against you have disadvantage until your next turn."),
        Define(Help, "Help", "An ally next to you has advantage on their next attack.") with { IsSelfOnly = false, IsForOthers = true },
        Define(Hide, "Hide", "Roll Stealth against what your enemies notice. Hidden, you attack with advantage and are hard to hit."),
        Define(Grapple, "Grapple", "Athletics against an enemy next to you. Held, they cannot move away. Counts as one attack.") with { IsSelfOnly = false },
        Define(Trip, "Knock down", "Athletics against an enemy next to you. On the ground, they are easier to hit up close. Counts as one attack.") with { IsSelfOnly = false },
        Define(Push, "Push away", "Athletics against an enemy next to you. They are pushed 5 feet. Counts as one attack.") with { IsSelfOnly = false },
        Define(BreakFree, "Break free", "Athletics or Acrobatics to get out of what holds you."),
        Define(Stabilize, "Stabilize", "Medicine, difficulty 10, to stop somebody next to you from dying.") with { IsSelfOnly = false },
        Define(Ready, "Ready an action", "Say what you wait for and what you do then. It uses your reaction."),
        Define(UseObject, "Use an object", "Pull a lever, drink a potion, throw a rope."),
        Define(Improvise, "Something else", "Whatever you can think of. Tell your Dungeon Master."),
        Define(StandUp, "Stand up", "Costs half of your speed.") with { Cost = ActionCost.Free },
    ];

    public static IReadOnlyList<ActionDefinition> Triggered { get; } =
    [
        new() { Id = Opportunity, Name = "Opportunity attack", Text = "Strike somebody who leaves your reach.", Cost = ActionCost.Reaction, Automation = Automation.Full, Trigger = new Trigger(Moment.LeavesReach), Change = new RollChange { Strikes = true } },
    ];

    public static bool IsContest(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Contests.Contains(action.Id);
    }

    public static bool IsOffered(ActionDefinition action, Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(combatant);
        return action.Id switch
        {
            StandUp => combatant.Has("prone"),
            BreakFree => combatant.Has("grappled") || combatant.Has("restrained"),
            _ => true,
        };
    }

    public static ActionDefinition AsBonus(string id)
    {
        var action = Standard.First(a => a.Id == id);
        return action with { Id = id + BonusSuffix, Cost = ActionCost.BonusAction };
    }

    private static ActionDefinition Define(string id, string name, string text) =>
        new() { Id = id, Name = name, Text = text, IsSelfOnly = true, Automation = Automation.Full };
}
