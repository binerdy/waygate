using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Checks;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// A saving throw in battle: what it is against, what may help, and the die.
internal sealed partial class SaveCard : UserControl
{
    private readonly GameContext game;
    private readonly Battle battle;
    private readonly PendingReaction reaction;
    private readonly Combatant reactor;
    private readonly ChallengeDraft draft;
    private readonly List<ActionDefinition> helps;

    public SaveCard(GameContext game, Battle battle, PendingReaction reaction, ChallengeDraft draft)
    {
        this.game = game;
        this.battle = battle;
        this.reaction = reaction;
        this.draft = draft;
        this.reactor = battle.Find(reaction.ReactorId)!;
        this.helps = [.. Foresight.Of(game, battle).TriggersOf(this.reactor).Where(t => reaction.ActionIds.Contains(t.Id))];
        this.IsTabStop = false;
        this.Render();
    }

    private void Render()
    {
        var ability = this.reaction.About?.Ability ?? Ability.Dexterity;
        var bonus = this.reactor.Saves.TryGetValue(ability, out var known) ? known : this.reactor.Abilities.Modifier(ability);
        var chosen = this.helps.FirstOrDefault(h => this.draft.HelpIds.Contains(h.Id));
        var added = chosen?.Change?.Bonus is { } text ? $" {ChallengeCard.WithSign(text)}" : string.Empty;
        var situation = new WayColumn(Tr("This happens"), [new WayNode(ReactionTexts.Happened(this.battle, this.reaction)) { State = WayState.Chosen, Detail = Tr($"{ability} save") }]);
        var help = new WayColumn(Tr("What helps?"), [.. this.helps.Select(this.NodeOf)]) { Share = 1.2 };
        var mode = CheckRules.ModeOf([this.reaction.About?.Mode ?? default, chosen?.Change?.Mode ?? default]);
        var end = DieEnd.Of(this.game, $"1d20 {Ui.WithSign(bonus)}{added}", mode, null, false, this.draft, _ => this.game.SendAsync(new AnswerReaction(this.battle.Id, this.reaction.Id, chosen?.Id)));
        this.Content = new WayGraph([situation, .. this.helps.Count > 0 ? [help] : Array.Empty<WayColumn>(), end]);
    }

    private WayNode NodeOf(ActionDefinition help) => new(Read(help.Name))
    {
        State = this.draft.HelpIds.Contains(help.Id) ? WayState.Chosen : WayState.Open,
        Source = SourceNames.Of(help),
        Detail = ReactionTexts.Consequence(this.reaction, this.reactor, help, null, help.SpellLevel),
        Tip = Read(help.Text),
        Tapped = () => this.Toggle(help.Id),
    };

    private Task Toggle(string id)
    {
        var isOn = !this.draft.HelpIds.Contains(id);
        this.draft.HelpIds.Clear();
        if (isOn)
        {
            this.draft.HelpIds.Add(id);
        }

        this.Render();
        return Task.CompletedTask;
    }
}
