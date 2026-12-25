using Waygate.App.Services;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;

namespace Waygate.App.Views;

internal static class Foresight
{
    public static BattleTurn Of(GameContext game, Battle battle) => new(battle, game.State.Get<GameMap>(battle.MapId), new CryptoDiceSource())
    {
        IsForPlayer = !game.IsDungeonMaster,
        Conditions = [.. game.Pack.Conditions.Where(c => c.Triggers.Count > 0)],
    };
}
