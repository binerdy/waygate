using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// The strip below the field. It never changes its height, or the map would jump with every click.
public sealed partial class ActionPanel : UserControl
{
    public const double Tall = 230;

    private readonly BattlePlan plan;
    private readonly Func<string, Task> aim;
    private readonly ContentControl guidance = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center, IsTabStop = false };
    private readonly TextBlock whisperText = Ui.Text(string.Empty, 13);

    public ActionPanel(BattlePlan plan, Func<string, Task> aim)
    {
        this.plan = plan;
        this.aim = aim;
        this.whisperText.MaxLines = 2;
        this.whisperText.TextTrimming = TextTrimming.CharacterEllipsis;
        this.whisperText.Visibility = Visibility.Collapsed;
        this.Height = Tall;
        this.Content = new Border
        {
            Child = new Live(plan.Game, () => LiveKey.Of(plan.Battle, plan.Map, plan.Version, plan.Game.Heroes, plan.Game.Hero?.Id), this.Render),
            Padding = new Thickness(18, 10, 14, 10),
            Background = Ui.Brush("PanelBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
    }

    public void Whisper(string? text)
    {
        this.whisperText.Text = text ?? string.Empty;
        this.whisperText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        this.guidance.Opacity = text is null ? 1 : 0;
    }

    private static Border Pip(string text, bool isFree)
    {
        var chip = Ui.Chip(text, isFree ? "SuccessBrush" : "PanelRaisedBrush", isFree ? "OnAccentBrush" : "TextSoftBrush");
        chip.Opacity = isFree ? 1 : 0.6;
        return chip;
    }

    private static string GuideFor(ActionDefinition chosen) => chosen switch
    {
        { Area: not null } => Tr($"{Read(chosen.Name)}: click where it should strike."),
        { MaxTargets: > 1 } => Tr($"{Read(chosen.Name)}: choose up to {chosen.MaxTargets} targets."),
        _ => Tr($"{Read(chosen.Name)}: click a glowing target."),
    };

    private static string GroupOf(ActionDefinition action) => action switch
    {
        { Cost: ActionCost.BonusAction } => Tr("Bonus action"),
        { Cost: ActionCost.Free } => Tr("Free"),
        { IsSpell: true } => Tr("Spells"),
        { IsAttack: true } => Tr("Weapons"),
        _ when action.Id.StartsWith("basic-", StringComparison.Ordinal) => Tr("Everybody can"),
        _ => Tr("Special abilities"),
    };

    private static int RankOf(ActionDefinition action) => action switch
    {
        { Cost: ActionCost.BonusAction } => 4,
        { Cost: ActionCost.Free } => 5,
        { IsAttack: true, IsSpell: false } => 0,
        { IsSpell: true } => 1,
        _ when action.Id.StartsWith("basic-", StringComparison.Ordinal) => 3,
        _ => 2,
    };

    private static string Describe(ActionDefinition action)
    {
        string[] parts = [ActionListEditor.Summarize(action), action.Automation == Automation.Text ? Tr("Your Dungeon Master decides what happens.") : string.Empty, Read(action.Text)];
        return string.Join(" · ", parts.Where(p => p.Length > 0));
    }

    private UIElement Render()
    {
        this.Whisper(null);
        return this.plan.Battle switch
        {
            { Status: BattleStatus.Initiative } battle => this.Initiative(battle),
            { Status: BattleStatus.Running } battle => this.Round(battle),
            { } => Ui.Soft(Tr("The battle is over.")),
            _ => new Border(),
        };
    }

    private UIElement Initiative(Battle battle)
    {
        var missing = battle.Combatants.Where(c => c.Initiative is null).ToList();
        if (!this.plan.Game.IsDungeonMaster)
        {
            return Ui.Column(4, Ui.Heading(Tr("Everyone rolls initiative")), Ui.Soft(missing.Count > 0 ? Tr($"Still waiting for {missing.Count}") : Tr("Your Dungeon Master starts any moment"))).Align(HorizontalAlignment.Center);
        }

        var begin = missing.Count == 0 ? Ui.Primary(Tr("Begin round 1"), () => this.plan.Game.SendAsync(new BeginRounds(battle.Id)), Glyph.Play) : Ui.Button(Tr("Begin anyway"), () => this.plan.Game.SendAsync(new BeginRounds(battle.Id)), Glyph.Play);
        return Ui.Rows("Auto,Auto,*", 8,
            Ui.Columns("*,Auto", 12, Ui.Heading(Tr("Initiative")), begin),
            Ui.Soft(Tr("Drag the tokens to where they should start.")),
            Ui.Scroll(Ui.Flow(8, [
                missing.Exists(c => c.Side != Side.Heroes) ? Ui.Primary(Tr("Roll for the others"), () => this.plan.Game.SendAsync(new RollInitiative(battle.Id)), Glyph.Star) : null,
                .. missing.Where(c => c.Side == Side.Heroes).Select(c => Ui.Button(Tr($"Roll for {c.Name}"), () => this.plan.Game.SendAsync(new RollInitiative(battle.Id, c.Id)))),
            ])));
    }

    private UIElement Round(Battle battle)
    {
        var actor = this.plan.Actor;
        var current = battle.Find(battle.CurrentId)?.Name ?? Tr("Somebody");
        var shown = actor ?? battle.Combatants.Where(this.plan.IsOwn).OrderByDescending(c => c.CharacterId == this.plan.Game.Hero?.Id).FirstOrDefault();
        if (shown is null)
        {
            return Ui.Heading(Tr($"{current} is acting")).Align(HorizontalAlignment.Center);
        }

        this.guidance.Content = this.Guide(battle, shown, actor is not null);
        var options = this.plan.OptionsFor(battle, shown).Where(o => o.Action.Trigger == ReactionTrigger.None && o.Action.Cost != ActionCost.Reaction).Select(o => (Option: o, Reason: this.plan.ReasonFor(battle, shown, o))).ToList();
        var groups = options.GroupBy(o => GroupOf(o.Option.Action)).OrderBy(g => RankOf(g.First().Option.Action)).Select(g => this.Group(g.Key, [.. g], shown));
        return Ui.Rows("38,38,*", 6, this.Head(battle, shown, current, actor is not null), Ui.Layers(this.guidance, this.whisperText), Ui.Scroll(Ui.Flow(14, groups)));
    }

    private Grid Head(Battle battle, Combatant shown, string current, bool isActing)
    {
        var isAble = isActing && !shown.IsDown;
        var name = Ui.Display(isActing ? shown.Name : Tr($"{current} is acting"), 21, isActing ? "AccentBrush" : "TextBrush");
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        return Ui.Columns("*,Auto,Auto", 14,
            name,
            Ui.Row(6,
                this.plan.Game.IsDungeonMaster ? null : Ui.Soft(Tr($"{shown.HitPoints} of {shown.MaxHitPoints} HP · AC {shown.ArmorClass}"), 13, false),
                isAble ? Pip(Tr("Action"), shown.Turn.HasAction || shown.Turn.AttacksLeft > 0) : null,
                isAble ? Pip(Tr("Bonus action"), shown.Turn.HasBonusAction) : null,
                shown.IsDown ? null : Pip(Tr("Reaction"), shown.HasReaction),
                isAble ? Pip(Tr($"{shown.Turn.FeetLeft} ft left"), shown.Turn.FeetLeft > 0) : null),
            isActing ? Ui.Primary(Tr("End turn"), () => this.plan.Game.SendAsync(new EndTurn(battle.Id)), Glyph.Check) : null);
    }

    private StackPanel Group(string name, IReadOnlyList<(ActionOption Option, string Reason)> options, Combatant shown)
    {
        var reasons = options.Select(o => o.Reason).Distinct().ToList();
        var shared = reasons is [{ Length: > 0 } only] ? only : null;
        var label = Ui.Label(name);
        return Ui.Column(5,
            shared is null ? label : Ui.Row(8, label, Ui.Soft(shared, 11, false)),
            Ui.Flow(6, options.OrderBy(o => o.Reason.Length > 0).Select(o => this.Option(o.Option, o.Reason, shared is null, shown))));
    }

    private Button Option(ActionOption option, string reason, bool showsReason, Combatant shown)
    {
        var chosen = option.Action;
        var isSelected = this.plan.Action?.Id == chosen.Id;
        var name = Read(chosen.Name);
        var button = Ui.Button(name, () => this.ChooseAsync(option, reason, shown), ink: isSelected ? "AccentBrush" : "TextBrush");
        if (reason.Length > 0)
        {
            button.Content = showsReason ? Ui.Row(6, Ui.Text(name, 13, "TextSoftBrush", wraps: false), Ui.Soft($"· {reason}", 11, false)) : Ui.Text(name, 13, "TextSoftBrush", wraps: false);
            button.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }

        if (isSelected)
        {
            button.Background = Ui.Brush("AccentSoftBrush");
        }

        button.Padding = new Thickness(11, 5, 11, 6);
        button.BorderBrush = Ui.Brush(isSelected ? "AccentBrush" : "LineBrush");
        var about = Describe(chosen);
        button.PointerEntered += (_, _) => this.Whisper(isSelected ? null : string.Join(": ", new[] { name, about }.Where(p => p.Length > 0)));
        button.PointerExited += (_, _) => this.Whisper(null);
        return button.Tip(string.Join("\n", new[] { name, reason.Length > 0 ? Tr($"Not now: {reason}") : string.Empty, about }.Where(t => t.Length > 0)));
    }

    private Task ChooseAsync(ActionOption option, string reason, Combatant shown)
    {
        var chosen = option.Action;
        if (reason.Length > 0)
        {
            this.plan.Explain($"{Read(chosen.Name)}: {reason}");
            return Task.CompletedTask;
        }

        if (chosen.Area is null && (chosen.IsSelfOnly || (ActionMenu.IsHelpful(chosen) && option.TargetIds.Count == 0)))
        {
            return this.plan.UseAsync(chosen, chosen.IsSelfOnly ? [shown.Id] : [], null);
        }

        this.plan.Choose(chosen);
        return Task.CompletedTask;
    }

    private UIElement Guide(Battle battle, Combatant shown, bool isActing)
    {
        if (battle.Pending.Count > 0)
        {
            var pass = battle.Pending[0].Trigger == ReactionTrigger.SavingThrow ? Tr("Roll for them") : Tr("Let it pass");
            return Ui.Row(10, Ui.Text(Tr($"Waiting for {string.Join(", ", battle.Pending.Select(p => battle.Find(p.ReactorId)?.Name))} to react."), brush: "AccentBrush"), this.plan.Game.IsDungeonMaster ? Ui.Button(pass, () => this.plan.Game.SendAsync(new AnswerReaction(battle.Id, battle.Pending[0].Id, null))) : null);
        }

        if (!isActing)
        {
            return Ui.Soft(shown.HitPoints > 0 ? Tr("Look around and plan ahead: point at an action to read what it does.") : Tr("You are down. Your death save comes on your next turn."));
        }

        if (shown.IsDead || shown is { IsDown: true, CharacterId: null })
        {
            return Ui.Soft(Tr($"{shown.Name} is out of the fight. End the turn."));
        }

        if (shown.IsDown)
        {
            return Ui.Soft(shown.IsStable ? Tr($"{shown.Name} is down but stable. End the turn.") : Tr($"{shown.Name} is down. Roll the death save, then end the turn."));
        }

        if (this.plan.Action is { } chosen)
        {
            return this.Aiming(battle, shown, chosen);
        }

        var hint = Ui.Soft(shown.Turn.FeetLeft > 0 && Board.CanMove(shown) ? Tr("Click a glowing cell to move, or choose what you do.") : Tr("Choose what you do, or end the turn."));
        return this.plan.Game.IsDungeonMaster ? Ui.Columns("*,Auto", 12, hint, Ui.Tick(Tr("Ignore the rules for this action"), this.plan.IgnoresRules, this.plan.IgnoreRules)) : hint;
    }

    private Grid Aiming(Battle battle, Combatant actor, ActionDefinition chosen)
    {
        var slots = this.plan.SlotLevels(actor, chosen);
        var possible = this.plan.PossibleTargets(battle);
        var names = battle.Combatants.Where(c => possible.Contains(c.Id)).Select(c => Ui.Button(c.Name, () => this.aim(c.Id), this.plan.Targets.Contains(c.Id) ? Glyph.Check : null));
        var people = new ScrollViewer { Content = Ui.Row(6, names), HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        return Ui.Columns("Auto,*,Auto,Auto,Auto", 10,
            Ui.Text(GuideFor(chosen), 14, "AccentBrush", true, false),
            people,
            slots.Count > 1 ? Ui.Choice(slots, this.plan.SpellLevel, l => Tr($"Slot level {l}"), l => this.plan.SpellLevel = l) : null,
            chosen.MaxTargets > 1 && chosen.Area is null ? Ui.Primary(Tr($"Do it ({this.plan.Targets.Count})"), () => this.plan.UseAsync(chosen, [.. this.plan.Targets], null)).Enabled(this.plan.Targets.Count > 0) : null,
            Ui.Button(Tr("Cancel"), () => this.plan.Choose(null)));
    }
}
