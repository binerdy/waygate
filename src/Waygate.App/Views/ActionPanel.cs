using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// The strip below the field. It never changes its height, or the map would jump with every click.
public sealed partial class ActionPanel : UserControl
{
    public const double Tall = 290;

    private readonly BattlePlan plan;
    private readonly Func<string, Task> aim;
    private readonly ContentControl guidance = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center, IsTabStop = false };
    private readonly TextBlock whisperText = Ui.Text(string.Empty, 13);
    private string? group;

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
        _ => Tr($"{Read(chosen.Name)}: click a target here or on the map."),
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

    private static WayState StateOf(bool isChosen, bool isBlocked)
    {
        if (isChosen)
        {
            return WayState.Chosen;
        }

        return isBlocked ? WayState.Blocked : WayState.Open;
    }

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
        var options = this.plan.OptionsFor(battle, shown).Where(o => o.Action.Trigger is null && o.Action.Cost != ActionCost.Reaction).Select(o => (Option: o, Reason: this.plan.ReasonFor(battle, shown, o))).ToList();
        return Ui.Rows("38,38,*", 6, this.Head(battle, shown, current, actor is not null), Ui.Layers(this.guidance, this.whisperText), this.Graph(battle, shown, options, actor is not null));
    }

    private WayGraph Graph(Battle battle, Combatant shown, List<(ActionOption Option, string Reason)> options, bool isActing)
    {
        var groups = options.GroupBy(o => GroupOf(o.Option.Action)).OrderBy(g => RankOf(g.First().Option.Action)).ToList();
        var open = groups.Find(g => g.Any(o => o.Option.Action.Id == this.plan.Action?.Id)) ?? groups.Find(g => g.Key == this.group) ?? groups.Find(g => g.Any(o => o.Reason.Length == 0)) ?? groups.FirstOrDefault();
        var known = open is null ? [] : open.OrderBy(o => o.Reason.Length > 0).ToList();
        var focus = !isActing || this.plan.IsBusy(battle) ? null : this.FocusOf(known);
        var kinds = groups.Select(g => new WayNode(g.Key)
        {
            State = StateOf(g.Key == open?.Key, g.All(o => o.Reason.Length > 0)),
            Badge = isActing ? $"{g.Count(o => o.Reason.Length == 0)}" : string.Empty,
            Tapped = () => this.OpenAsync(g.Key),
        });
        var what = new WayColumn(Tr("What?"), [.. kinds]) { Share = 0.8 };
        var how = new WayColumn(Tr("With what?"), [.. known.Select(o => this.NodeOf(o.Option, o.Reason, focus?.Action.Id == o.Option.Action.Id, isActing, shown))]) { Share = focus is null ? 2.4 : 1.3, Lanes = focus is null && known.Count > 4 ? 2 : 1 };
        return new WayGraph([what, how, .. focus is null ? Array.Empty<WayColumn>() : [this.WhomColumn(battle, shown, focus)]], true);
    }

    // Without a choice the first attack that costs nothing is taken, so that one click on a target is enough.
    private ActionOption? FocusOf(List<(ActionOption Option, string Reason)> known)
    {
        if (this.plan.Action is { } chosen)
        {
            return known.Find(o => o.Option.Action.Id == chosen.Id).Option;
        }

        return known.Find(o => o is { Reason.Length: 0, Option: { Action: { SpellLevel: 0, ResourceId: null, Area: null, Damage.Count: > 0, MaxTargets: <= 1 }, TargetIds.Count: > 0 } }).Option;
    }

    private WayColumn WhomColumn(Battle battle, Combatant actor, ActionOption focus)
    {
        var chosen = focus.Action;
        if (chosen.Area is not null)
        {
            return new WayColumn(Tr("Where?"), [new WayNode(Tr("Click the map")) { Detail = ActionListEditor.Summarize(chosen) }]) { Share = 1.3 };
        }

        var ids = this.plan.IgnoresRules ? battle.Combatants.Select(c => c.Id) : focus.TargetIds;
        var board = new Board(battle, this.plan.Map, !this.plan.Game.IsDungeonMaster);
        var targets = ids.Select(battle.Find).OfType<Combatant>().Select(t => (Target: t, Feet: board.DistanceFeet(actor, t))).OrderBy(t => t.Feet);
        return new WayColumn(Tr("On whom?"), [.. targets.Select(t => this.TargetNode(battle, actor, chosen, t.Target, t.Feet))]) { Share = 1.3 };
    }

    private WayNode TargetNode(Battle battle, Combatant actor, ActionDefinition chosen, Combatant target, int feet)
    {
        var outlook = chosen.IsAttack ? Foresight.Of(this.plan.Game, battle).Foresee(actor, chosen, target) : null;
        var knowsDefence = this.plan.Game.IsDungeonMaster || this.plan.IsOwn(target);
        List<string> about = [Tr($"{feet} ft"), outlook is null or { Mode: RollMode.Normal } ? string.Empty : Tr(outlook.Mode), .. outlook?.Applies.Select(ReactionTexts.Extra) ?? []];
        return new WayNode(target.Name)
        {
            State = this.plan.Targets.Contains(target.Id) ? WayState.Chosen : WayState.Open,
            Detail = string.Join(" · ", about.Where(t => t.Length > 0)),
            Badge = knowsDefence && outlook is not null ? DieEnd.Percent(outlook.Chance) : string.Empty,
            Tapped = () => this.StrikeAsync(chosen, target.Id),
        };
    }

    private Task StrikeAsync(ActionDefinition chosen, string targetId)
    {
        if (this.plan.Action is null)
        {
            this.plan.Choose(chosen);
        }

        return this.aim(targetId);
    }

    private Task OpenAsync(string name)
    {
        this.group = name;
        if (this.plan.Action is not null)
        {
            this.plan.Choose(null);
        }
        else
        {
            this.plan.Rebuild();
        }

        return Task.CompletedTask;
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

    private WayNode NodeOf(ActionOption option, string reason, bool isFocus, bool isActing, Combatant shown)
    {
        var action = option.Action;
        var name = Read(action.Name);
        var about = Describe(action);
        return new WayNode(name)
        {
            State = StateOf(isFocus, reason.Length > 0),
            Source = action.Source.Length > 0 && action.Source != "Spell" ? SourceNames.Of(action) : string.Empty,
            Detail = reason.Length > 0 && isActing ? reason : ActionListEditor.Summarize(action),
            Tip = string.Join("\n", new[] { name, reason.Length > 0 ? Tr($"Not now: {reason}") : string.Empty, about }.Where(t => t.Length > 0)),
            Hovered = isOver => this.Whisper(isOver && this.plan.Action?.Id != action.Id ? string.Join(": ", new[] { name, about }.Where(p => p.Length > 0)) : null),
            Tapped = () => this.ChooseAsync(option, reason, shown),
        };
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
            var pass = battle.Pending[0].Moment == Moment.SavingThrow ? Tr("Roll for them") : Tr("Let it pass");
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
            return this.Aiming(shown, chosen);
        }

        var hint = Ui.Soft(shown.Turn.FeetLeft > 0 && Board.CanMove(shown) ? Tr("Click a glowing cell to move, or choose what you do.") : Tr("Choose what you do, or end the turn."));
        return this.plan.Game.IsDungeonMaster ? Ui.Columns("*,Auto", 12, hint, Ui.Tick(Tr("Ignore the rules for this action"), this.plan.IgnoresRules, this.plan.IgnoreRules)) : hint;
    }

    private Grid Aiming(Combatant actor, ActionDefinition chosen)
    {
        var slots = this.plan.SlotLevels(actor, chosen);
        return Ui.Columns("*,Auto,Auto,Auto", 10,
            Ui.Text(GuideFor(chosen), 14, "AccentBrush", true, false),
            slots.Count > 1 ? Ui.Choice(slots, this.plan.SpellLevel, l => Tr($"Slot level {l}"), l => this.plan.SpellLevel = l) : null,
            chosen.MaxTargets > 1 && chosen.Area is null ? Ui.Primary(Tr($"Do it ({this.plan.Targets.Count})"), () => this.plan.UseAsync(chosen, [.. this.plan.Targets], null)).Enabled(this.plan.Targets.Count > 0) : null,
            Ui.Button(Tr("Cancel"), () => this.plan.Choose(null)));
    }
}
