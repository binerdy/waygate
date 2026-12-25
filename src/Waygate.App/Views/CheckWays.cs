using Waygate.App.Services;
using Waygate.Core.Campaigns;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

internal static class CheckWays
{
    public static List<CheckWay> All(GameContext game) =>
    [
        .. game.Pack.Skills.OrderBy(s => Tr(s.Name), Words.Order).Select(s => new CheckWay(s.Ability, s.Id)),
        .. Enum.GetValues<Ability>().Select(a => new CheckWay(a)),
    ];
}
