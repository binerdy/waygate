using Waygate.Core.Dice;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

// Tries commands on a copy of what the player sees, so the model learns at once what the rules refuse.
internal static class Rehearsal
{
    public static string? Problem(IGameSession session, IReadOnlyList<Command> commands)
    {
        var engine = new CampaignEngine(session.State, session.Pack, new CryptoDiceSource(), TimeProvider.System);
        return commands.Select(c => engine.Execute(Actor.Player(session.MemberId!), c).Error).FirstOrDefault(e => e is not null);
    }
}
