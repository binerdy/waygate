namespace Waygate.Core.Battles;

internal static class PassingConditions
{
    private static readonly string[] OfBattles =
    [
        "blinded", "charmed", "deafened", "frightened", "grappled", BasicActions.Hidden, "incapacitated", "invisible", "paralyzed", "prone", "restrained", "stunned",
    ];

    public static IReadOnlyList<string> AfterBattle(IReadOnlyList<string> conditions, bool isDown) =>
        [.. conditions.Where(c => !OfBattles.Contains(c) && (isDown || c != Combatant.Unconscious))];

    public static IReadOnlyList<string> AfterLongRest(IReadOnlyList<string> conditions) => [.. AfterBattle(conditions, false).Where(c => c != "poisoned")];
}
