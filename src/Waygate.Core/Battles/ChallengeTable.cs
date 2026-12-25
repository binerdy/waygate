namespace Waygate.Core.Battles;

public static class ChallengeTable
{
    private static readonly (double Challenge, int Experience)[] Steps =
    [
        (0, 10), (0.125, 25), (0.25, 50), (0.5, 100), (1, 200), (2, 450), (3, 700), (4, 1100), (5, 1800), (6, 2300), (7, 2900), (8, 3900), (9, 5000), (10, 5900),
        (11, 7200), (12, 8400), (13, 10000), (14, 11500), (15, 13000), (16, 15000), (17, 18000), (18, 20000), (19, 22000), (20, 25000), (21, 33000), (22, 41000),
        (23, 50000), (24, 62000), (25, 75000), (26, 90000), (27, 105000), (28, 120000), (29, 135000), (30, 155000),
    ];

    // Encounter budgets per character from SRD 5.2.1 (CC-BY-4.0): low, moderate, high.
    private static readonly int[][] Budgets =
    [
        [50, 75, 100], [100, 150, 200], [150, 225, 400], [250, 375, 500], [500, 750, 1100], [600, 1000, 1400], [750, 1300, 1700], [1000, 1700, 2100], [1300, 2000, 2600], [1600, 2300, 3100],
        [1900, 2900, 4100], [2200, 3700, 4700], [2600, 4200, 5400], [2900, 4900, 6200], [3300, 5400, 7800], [3800, 6100, 9800], [4500, 7200, 11700], [5000, 8700, 14200], [5500, 10700, 17200], [6400, 13200, 22000],
    ];

    public static int ExperienceFor(double challenge) => Steps.Last(s => s.Challenge <= Math.Max(0, challenge)).Experience;

    public static double ChallengeFor(double experience) => Steps.MinBy(s => Math.Abs(Math.Log(Math.Max(1, experience) / s.Experience))).Challenge;

    // Like the challenge, but between the steps too, so that a small difference in experience is not lost.
    public static double StrengthFor(double experience)
    {
        var index = Array.FindLastIndex(Steps, s => s.Experience <= experience);
        if (index < 0 || index == Steps.Length - 1)
        {
            return Steps[Math.Max(0, index)].Challenge;
        }

        var (from, to) = (Steps[index], Steps[index + 1]);
        return from.Challenge + ((to.Challenge - from.Challenge) * (experience - from.Experience) / (to.Experience - from.Experience));
    }

    public static int Budget(IEnumerable<int> levels, Difficulty difficulty) => levels.Sum(l => Budgets[Math.Clamp(l, 1, 20) - 1][(int)difficulty]);
}
