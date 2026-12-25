using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

// Only the difference between before and after is applied, so whatever the player writes meanwhile stays.
internal sealed record HeroPlan(string CharacterId, Character Before, Character After, bool IsSent)
{
    public static bool IsDirect(Character hero) => hero.Status is CharacterStatus.Draft or CharacterStatus.ChangesRequested;

    // The version the player is writing on: the hero itself, or the changes suggested to the Dungeon Master.
    public static Character TargetOf(CampaignState state, Character hero) => IsDirect(hero) ? hero : ChangeOf(state, hero).Edited;

    public Character ApplyTo(Character target)
    {
        var answers = this.After.Comments.Except(this.Before.Comments).ToList();
        return HeroMerge.Apply(target, this.Before, this.After) with { Comments = [.. target.Comments.Select(c => answers.Find(a => a.Id == c.Id) ?? c)] };
    }

    public IReadOnlyList<Command> Commands(IGameSession session)
    {
        if (session.State.Get<Character>(this.CharacterId) is not { } hero)
        {
            return [];
        }

        var edited = this.ApplyTo(TargetOf(session.State, hero));
        if (!IsDirect(hero))
        {
            return [new SaveHeroChange(ChangeOf(session.State, hero) with { Edited = edited, Status = this.IsSent || session.Status != ConnectionStatus.Online ? CharacterStatus.Submitted : CharacterStatus.Draft })];
        }

        return this.IsSent ? [new SaveCharacter(edited), new SubmitCharacter(hero.Id)] : [new SaveCharacter(edited)];
    }

    private static HeroChange ChangeOf(CampaignState state, Character hero) => state.Get<HeroChange>(HeroChange.IdOf(hero.Id)) ?? HeroChange.Of(hero);
}
