using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class BattleProposalTools(IGameSession session, TimeProvider timeProvider, Action<string> proposed)
{
    private const int MaxOpponents = 30;
    private const int MaxText = 4000;
    private const int MaxName = 120;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ProposeBattleAsync, "propose_battle", "Suggests a prepared battle to the Dungeon Master. Nothing is saved to the campaign until the Dungeon Master accepts it."),
    ];

    private static string Limit(string? text, int length)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        return trimmed.Length <= length ? trimmed : trimmed[..length];
    }

    private async Task<string> ProposeBattleAsync(
        [Description("A short title.")] string name,
        [Description("Who fights against the heroes.")] IReadOnlyList<OpponentDraft> opponents,
        [Description("Low, Moderate or High. When given, the opponents are scaled to the heroes.")] string? difficulty = null,
        [Description("Tactics, surprises and what happens when they flee. Only the Dungeon Master reads this.")] string? notes = null,
        [Description("Name of an existing map. Left out, the battle takes place on an empty field.")] string? map = null,
        [Description("One sentence for the Dungeon Master: why this fits.")] string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var problems = new List<string>();
        var combatants = opponents.SelectMany(o => this.Find(o, problems)).Take(MaxOpponents).ToList();
        if (combatants.Count == 0)
        {
            return string.Join('\n', ["Nothing was proposed: there are no opponents.", .. problems]);
        }

        var field = session.State.All<GameMap>().FirstOrDefault(m => m.Name.Equals(map?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (field is null && !string.IsNullOrWhiteSpace(map))
        {
            problems.Add($"There is no map \"{map}\", so the battle uses an empty field.");
        }

        var battle = new Battle { Name = Limit(name, MaxName), Notes = Limit(notes, MaxText), MapId = field?.Id, Combatants = EncounterBuilder.Number(combatants) };
        if (Enum.TryParse<Difficulty>(difficulty, true, out var wanted))
        {
            battle = battle with { Combatants = [.. EncounterScaler.Adjust(battle, this.Levels(), wanted).Select(a => a.After)] };
        }

        var proposal = new BattleProposal { Battle = EncounterBuilder.Arrange(battle, field), Reason = Limit(reason, MaxText), At = timeProvider.GetUtcNow() };
        if ((await session.SendAsync(new PutDocument(proposal, "Proposal by the assistant"), cancellationToken)).Error is { } error)
        {
            throw new RuleException(error);
        }

        proposed(proposal.Id);
        return string.Join('\n', [$"Proposed the battle \"{battle.Name}\" with {string.Join(", ", battle.Combatants.Select(c => c.Name))}. It waits for the Dungeon Master.", .. problems]);
    }

    private List<int> Levels() => [.. session.State.All<Character>().Where(c => c is { IsActive: true, Status: CharacterStatus.Approved }).Select(c => c.Level).DefaultIfEmpty(1)];

    private IEnumerable<Combatant> Find(OpponentDraft draft, List<string> problems)
    {
        var count = Math.Clamp(draft.Count, 1, MaxOpponents);
        if (new CampaignDirectory(session.State).Named(draft.Name) is [var node] && session.State.Get<CatalogEntry>(node.Id) is { Stats: { } stats } entry)
        {
            return Enumerable.Repeat(0, count).Select(_ => CombatantFactory.From(stats, entry: entry));
        }

        if (session.Pack.Creatures.FirstOrDefault(c => c.Name.Equals(draft.Name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } creature)
        {
            return Enumerable.Repeat(0, count).Select(_ => CombatantFactory.From(creature));
        }

        problems.Add(string.Create(CultureInfo.InvariantCulture, $"\"{draft.Name}\" is neither a creature of the rules nor an entry with fighting values."));
        return [];
    }
}
