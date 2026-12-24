using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class TableTools(IGameSession session)
{
    private const int MaxLines = 100;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ListHeroes, "list_heroes", "Lists the player characters with level, class, hit points, spell slots, conditions, inventory and weaknesses."),
        ToolFactory.Create(this.ReadLog, "read_recent_log", "Returns the latest lines of the campaign log: story, discoveries, rolls and battles, oldest first."),
        ToolFactory.Create(this.ListBattles, "list_battles", "Lists prepared, running and finished battles with their combatants."),
    ];

    private static string Describe(Battle battle)
    {
        var lines = new List<string> { $"{battle.Name} (id: {battle.Id}): {battle.Status}{(battle.Status == BattleStatus.Running ? $", round {battle.Round}, turn of {battle.Find(battle.CurrentId)?.Name ?? "somebody hidden"}" : string.Empty)}" };
        if (battle.Notes.Length > 0)
        {
            lines.Add($"Notes: {battle.Notes}");
        }

        lines.AddRange(battle.Combatants.Select(Describe));
        return string.Join('\n', lines);
    }

    private static string Describe(Combatant combatant)
    {
        var health = combatant.Health.Length > 0 ? combatant.Health : $"HP {combatant.HitPoints}/{combatant.MaxHitPoints}, AC {combatant.ArmorClass}";
        var conditions = combatant.Conditions.Count > 0 ? $", {string.Join(", ", combatant.Conditions)}" : string.Empty;
        return $"- {combatant.Name} ({combatant.Side}): {health}{conditions}{(combatant.IsHidden ? ", hidden from players" : string.Empty)}";
    }

    private string ListHeroes()
    {
        var heroes = session.State.All<Character>().Where(c => c.IsActive).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return heroes.Count == 0 ? "There are no heroes yet." : string.Join("\n\n", [$"{Quantity.Of(heroes.Count, "hero", "heroes")}:", .. heroes.Select(h => string.Join('\n', HeroText.Describe(h, session)))]);
    }

    private string ReadLog([Description("How many lines, 1 to 100.")] int count = 20)
    {
        var state = session.State;
        var lines = state.All<LogEntry>().OrderByDescending(l => l.At).Take(Math.Clamp(count, 1, MaxLines)).Reverse().ToList();
        return lines.Count == 0 ? "The log is empty." : string.Join('\n', [$"{lines.Count} log lines:", .. lines.Select(l => this.Describe(state, l))]);
    }

    private string Describe(CampaignState state, LogEntry line)
    {
        var names = line.CharacterIds.Select(id => state.Get<Character>(id)?.Name).OfType<string>().ToList();
        var recipients = names.Count > 0 ? $"only {string.Join(", ", names)}" : "only the Dungeon Master";
        var audience = !session.IsDungeonMaster || line.IsForEveryone ? string.Empty : $" ({recipients})";
        return $"{line.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC [{line.Kind}]{audience} {line.Text}";
    }

    private string ListBattles()
    {
        var battles = session.State.All<Battle>().OrderBy(b => b.Status == BattleStatus.Running ? 0 : 1).ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return battles.Count == 0 ? "There are no battles." : string.Join("\n\n", [$"{Quantity.Of(battles.Count, "battle")}:", .. battles.Select(Describe)]);
    }
}
