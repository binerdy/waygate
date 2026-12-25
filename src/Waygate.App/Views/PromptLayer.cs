using System.Globalization;
using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// Puts whatever the game is waiting for right in front of the person who has to act.
public sealed partial class PromptLayer : UserControl
{
    // Long enough that a click meant for something else is never a roll.
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(900);

    private readonly GameContext game;
    private readonly DispatcherTimer ripening = new() { Interval = Grace };
    private ChallengeDraft draft = new();
    private string known = string.Empty;
    private string? postponed;
    private bool isRipe;
    private Border? open;

    public PromptLayer(GameContext game)
    {
        this.game = game;
        this.IsTabStop = false;
        this.ripening.Tick += (_, _) => this.Ripen();
        this.Unloaded += (_, _) => this.ripening.Stop();
        this.Content = new Live(game, () => LiveKey.Of(this.Check(), this.Battle()?.Status, this.Unrolled(), this.Reaction(), this.Dying(), game.Services.Settings.DiceSkinId, this.postponed), this.Render);
    }

    private static TextBlock Centered(TextBlock block)
    {
        block.TextAlignment = TextAlignment.Center;
        block.HorizontalAlignment = HorizontalAlignment.Center;
        return block;
    }

    private static Border Wide(string title, UIElement graph)
    {
        var card = Frame(Ui.Rows("Auto,*", 14, Centered(Ui.Display(title, 26, "AccentBrush")), graph), 1000);
        card.Margin = new Thickness(20);
        card.HorizontalAlignment = HorizontalAlignment.Stretch;
        card.MaxHeight = 560;
        return card;
    }

    private static Border Frame(UIElement content, double width = 400)
    {
        var card = Ui.Card(content, 26, "PanelRaisedBrush").At(maxWidth: width);
        card.MinWidth = 400;
        card.BorderBrush = Ui.Brush("AccentBrush");
        card.BorderThickness = new Thickness(2);
        card.CornerRadius = new CornerRadius(18);
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        return card;
    }

    private (Check Check, Character Hero)? Check()
    {
        if (this.game.IsDungeonMaster)
        {
            return null;
        }

        foreach (var check in this.game.State.All<Check>().Where(c => c.IsOpen).OrderBy(c => c.At))
        {
            if (this.game.OwnHeroes.FirstOrDefault(h => check.CharacterIds.Contains(h.Id) && check.ResultOf(h.Id) is null or { IsUndecided: true }) is { } hero)
            {
                return (check, hero);
            }
        }

        return null;
    }

    private Battle? Battle() => this.game.State.Scene is { Kind: SceneKind.Battle } scene ? this.game.State.Get<Battle>(scene.TargetId) : null;

    private bool IsMine(Combatant? combatant) => combatant is not null && (this.game.IsDungeonMaster ? combatant.CharacterId is not { } id || this.game.State.Get<Character>(id)?.MemberId is null : this.game.OwnHeroes.Any(h => h.Id == combatant.CharacterId));

    private Combatant? Unrolled() => this.game.IsDungeonMaster || this.Battle() is not { Status: BattleStatus.Initiative } battle ? null : battle.Combatants.FirstOrDefault(c => c.Initiative is null && this.IsMine(c));

    private PendingReaction? Reaction() => this.Battle() is { Status: BattleStatus.Running } battle ? battle.Pending.FirstOrDefault(p => this.IsMine(battle.Find(p.ReactorId))) : null;

    private Combatant? Dying()
    {
        if (this.game.IsDungeonMaster || this.Battle() is not { Status: BattleStatus.Running } battle)
        {
            return null;
        }

        return battle.Find(battle.CurrentId) is { IsDown: true, IsStable: false, IsDead: false } current && this.IsMine(current) ? current : null;
    }

    private string Wanted()
    {
        if (this.Reaction() is { } reaction)
        {
            return reaction.Id;
        }

        if (this.Check() is { } wanted)
        {
            return $"{wanted.Check.Id} {wanted.Hero.Id} {wanted.Check.ResultOf(wanted.Hero.Id)?.Helped.Count}";
        }

        if (this.Unrolled() is { } fighter)
        {
            return $"initiative {fighter.Id}";
        }

        return this.Dying() is { } dying ? $"save {this.Battle()!.Round} {dying.Id}" : string.Empty;
    }

    private void Ripen()
    {
        this.ripening.Stop();
        this.isRipe = true;
        if (this.open is { } shown)
        {
            shown.IsHitTestVisible = true;
            shown.Opacity = 1;
        }
    }

    private Task PostponeAsync(string? id)
    {
        this.postponed = id;
        this.game.Refresh();
        return Task.CompletedTask;
    }

    private UIElement Render()
    {
        var wanted = this.Wanted();
        if (wanted != this.known)
        {
            this.known = wanted;
            this.draft = new ChallengeDraft();
            this.isRipe = false;
            this.ripening.Stop();
            this.ripening.Start();
        }

        if (wanted.Length == 0)
        {
            this.open = null;
            return new Border { IsHitTestVisible = false };
        }

        if (this.postponed == wanted)
        {
            this.open = null;
            return this.Reminder();
        }

        this.open = this.CardFor();
        this.open.IsHitTestVisible = this.isRipe;
        this.open.Opacity = this.isRipe ? 1 : 0.55;
        return this.open;
    }

    private Button Reminder()
    {
        var button = Ui.Primary(Tr("You still have to roll"), () => this.PostponeAsync(null), Glyph.Star);
        button.CornerRadius = new CornerRadius(20);
        button.Margin = new Thickness(0, 0, 0, this.Battle() is null ? 18 : ActionPanel.Tall + 18);
        return button.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom);
    }

    private Border CardFor()
    {
        if (this.Reaction() is { } reaction)
        {
            return this.ReactionFor(this.Battle()!, reaction);
        }

        if (this.Check() is { } wanted)
        {
            return this.CheckFor(wanted.Check, wanted.Hero);
        }

        if (this.Unrolled() is { } fighter)
        {
            return this.DieCard(Tr("Roll initiative!"), fighter.Name, Tr("The highest result acts first."), this.game.State.Info.AllowsPhysicalDice, n => new RollInitiative(this.Battle()!.Id, fighter.Id, n));
        }

        return this.Dying() is { } dying
            ? this.DieCard(Tr("Hold on!"), Tr($"{dying.Name} is dying"), Tr($"Death save: 10 or more helps. {dying.DeathSaveSuccesses} of 3 successes, {dying.DeathSaveFailures} of 3 failures."), false, _ => new RollDeathSave(this.Battle()!.Id, dying.Id))
            : new Border();
    }

    private Border DieCard(string title, string subject, string hint, bool allowsPhysical, Func<int?, Command> command)
    {
        var die = new DiePreview { Sides = 20, SkinId = this.game.Services.Settings.DiceSkinId, IsInviting = true, Width = 190, Height = 190 };
        var button = Ui.Ghost(die, () => this.game.SendAsync(command(null)), Tr("Roll the die"));
        button.HorizontalAlignment = HorizontalAlignment.Center;
        var natural = string.Empty;
        var physical = allowsPhysical
            ? Ui.Row(6, Ui.Input(natural, t => natural = t, "1–20").At(width: 76), Ui.Button(Tr("I rolled a real die"), async () =>
            {
                if (int.TryParse(natural, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                {
                    await this.game.SendAsync(command(number));
                }
            })).Align(HorizontalAlignment.Center)
            : null;
        return Frame(Ui.Column(10, Centered(Ui.Display(title, 28, "AccentBrush")), Centered(Ui.Heading(subject)), Centered(Ui.Soft(hint)), button, Centered(Ui.Soft(Tr("Click your die"), 12)), physical, Ui.Link(Tr("Later"), () => _ = this.PostponeAsync(this.known)).Align(HorizontalAlignment.Center)));
    }

    private Border ReactionFor(Battle battle, PendingReaction reaction)
    {
        var name = battle.Find(reaction.ReactorId)!.Name;
        return reaction.Moment == Core.Rules.Moment.SavingThrow
            ? Wide(Tr($"{name}, roll!"), new SaveCard(this.game, battle, reaction, this.draft))
            : Wide(Tr($"{name}: react?"), new ReactionCard(this.game, battle, reaction));
    }

    private Border CheckFor(Check check, Character hero)
    {
        if (check.ResultOf(hero.Id) is { } result)
        {
            return Wide(Tr($"{hero.Name}: once more?"), new SecondChanceCard(this.game, check, hero, result));
        }

        var graph = new ChallengeCard(this.game, check, hero, this.draft);
        var later = Ui.Link(Tr("Later"), () => _ = this.PostponeAsync(this.known)).Align(HorizontalAlignment.Center);
        return Wide(Tr($"{hero.Name}, roll!"), Ui.Rows("*,Auto", 8, graph, later));
    }
}
