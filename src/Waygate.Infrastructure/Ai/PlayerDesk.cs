using Waygate.Core;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

// What the tools of a player have in common: whose hero it is, and where suggestions wait.
internal sealed class PlayerDesk(IGameSession session, SuggestionBox suggestions, Action<string> proposed)
{
    private const int MaxReason = 2000;

    public IGameSession Session => session;

    public CampaignState State => session.State;

    public SuggestionBox Suggestions => suggestions;

    private List<Character> OwnHeroes => [.. this.State.All<Character>().Where(c => c.IsActive && c.MemberId is not null && c.MemberId == session.MemberId).OrderBy(c => c.Name, StringComparer.CurrentCulture)];

    public static string Answer(Func<string> work)
    {
        try
        {
            return work();
        }
        catch (RuleException exception)
        {
            return $"Nothing was proposed: {exception.Message}";
        }
    }

    // These are for the model alone and never reach a screen.
    public static RuleException No(string reason) => new(reason);

    public static string Limit(string? text, int length)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        return trimmed.Length <= length ? trimmed : trimmed[..length];
    }

    public static bool IsCalled(string wanted, string id, string name) =>
        wanted.Trim().Equals(id, StringComparison.OrdinalIgnoreCase) || wanted.Trim().Equals(name, StringComparison.OrdinalIgnoreCase);

    public Character Hero(string? nameOrId)
    {
        var own = this.OwnHeroes;
        if (own.Count == 0)
        {
            var free = this.State.All<Character>().Where(c => c is { IsActive: true, MemberId: null }).Select(c => c.Name).ToList();
            throw No(free.Count == 0 ? "This player has no character yet. The Dungeon Master has to add one." : $"This player has no character yet. Free ones: {string.Join(", ", free)}. Use propose_hero_step with ChooseCharacter.");
        }

        if (string.IsNullOrWhiteSpace(nameOrId))
        {
            return own is [var only] ? only : throw No($"This player has several characters. Say which one: {string.Join(", ", own.Select(h => h.Name))}.");
        }

        return own.Find(h => IsCalled(nameOrId, h.Id, h.Name)) ?? throw No($"\"{nameOrId}\" is not a character of this player. Theirs: {string.Join(", ", own.Select(h => h.Name))}.");
    }

    public Picture Picture(string nameOrId)
    {
        var fitting = this.State.All<Picture>().Where(p => IsCalled(nameOrId, p.Id, p.Name)).ToList();
        return fitting switch
        {
            [var only] => only,
            [] => throw No($"There is no picture \"{nameOrId}\". Use list_hero_options with Pictures."),
            _ => throw No($"Several pictures are called \"{nameOrId}\". Use an id: {string.Join(", ", fitting.Select(p => p.Id))}."),
        };
    }

    public string Suggest(string title, IReadOnlyList<Command> commands, string? reason, IReadOnlyList<SuggestionDetail>? details = null, IReadOnlyList<HeroDifference>? changes = null, Func<CampaignState, bool>? stillFits = null) =>
        this.Put(new Suggestion { Topic = SuggestionTopic.Table, Title = title, Reason = reason ?? string.Empty, Details = details ?? [], Changes = changes ?? [], Commands = _ => commands, StillFits = stillFits ?? (_ => true) });

    public string Put(Suggestion suggestion, string? replacedId = null)
    {
        if (Rehearsal.Problem(session, suggestion.Commands(session)) is { } problem)
        {
            throw No(problem);
        }

        suggestions.Put(suggestion with { Reason = Limit(suggestion.Reason, MaxReason) }, replacedId);
        proposed(suggestion.Id);
        return "Proposed. It waits for the player to accept it and has not happened yet.";
    }
}
