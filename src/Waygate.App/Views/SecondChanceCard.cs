using System.Globalization;
using Waygate.App.Services;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// The die has fallen, but something the hero carries can still turn it around.
internal sealed partial class SecondChanceCard : UserControl
{
    public SecondChanceCard(GameContext game, Check check, Character hero, CheckResult result)
    {
        this.IsTabStop = false;
        var chances = CheckRules.SecondChances(game.SheetOf(hero), check.Kind, result.Way ?? new CheckWay(check.Ability, check.SkillId));
        Task Turn(string? id) => game.SendAsync(new TurnCheck(check.Id, hero.Id, id));
        var rolled = new WayNode(Read(check.Title))
        {
            State = WayState.Chosen,
            Badge = result.Roll.Total.ToString(CultureInfo.InvariantCulture),
            Detail = result.IsSuccess == false ? Tr("Not enough") : Tr("Whether it is enough only your Dungeon Master knows."),
        };
        var nodes = chances.Select(c => new WayNode(Read(c.Name))
        {
            Source = SourceNames.Of(c),
            Detail = ChallengeCard.Effect(c),
            Tip = Read(c.Text),
            Tapped = () => Turn(c.Id),
        });
        this.Content = new WayGraph([new WayColumn(Tr("Your roll"), [rolled]), new WayColumn(Tr("Turn it around?"), [.. nodes, new WayNode(Tr("Leave it at that")) { Tapped = () => Turn(null) }]) { Share = 1.5 }]);
    }
}
