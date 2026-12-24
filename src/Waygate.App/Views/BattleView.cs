using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class BattleView : UserControl
{
    private readonly GameContext game;
    private readonly SignalPlayer signals;
    private readonly string battleId;
    private readonly BoardCanvas board;
    private readonly HashSet<string> targets = [];
    private string? selectedId;
    private ActionDefinition? action;
    private int spellLevel;
    private bool ignoresRules;
    private int version;

    public BattleView(GameContext game, SignalPlayer signals, string battleId)
    {
        this.game = game;
        this.signals = signals;
        this.battleId = battleId;
        this.board = new BoardCanvas { PictureLoader = game.PictureBytesAsync, CanDragTokens = game.IsDungeonMaster };
        this.board.CellTapped += async (_, e) => await Ui.RunAsync(null, () => this.OnCellAsync(e.Cell));
        this.board.CellHovered += (_, e) => this.OnHover(e.Cell);
        this.board.TokenTapped += async (_, e) => await Ui.RunAsync(null, () => this.OnTokenAsync(e.TokenId));
        this.board.TokenDropped += async (_, e) => await this.game.SendAsync(new MoveCombatant(this.battleId, e.TokenId, e.Cell, true));
        this.Loaded += (_, _) =>
        {
            this.signals.Animated += this.OnAnimated;
            this.board.FitToView();
        };
        this.Unloaded += (_, _) => this.signals.Animated -= this.OnAnimated;
        var feed = new Live(game, () => LiveKey.Of(this.Battle, this.Map, this.version), this.Feed);
        var bar = new Live(game, () => LiveKey.Of(this.Battle, this.Map, this.version, this.Hero(this.Actor)), this.Bar);
        var field = Ui.Rows("*,Auto", 0, Ui.Layers(this.board, feed, Ui.IconButton(Glyph.Fit, Tr("Show the whole field"), this.board.FitToView, "TextBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(10, 10)), bar);
        this.Content = game.IsDungeonMaster
            ? Ui.Columns("*,300", 0, field, new Border { Child = Ui.Scroll(new Live(game, () => LiveKey.Of(this.Battle, this.selectedId), this.Desk), 14), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) })
            : field;
    }

    private static GameMap EmptyField { get; } = new() { Id = "field" };

    private Battle? Battle => this.game.State.Get<Battle>(this.battleId);

    private GameMap Map => this.game.State.Get<GameMap>(this.Battle?.MapId) ?? EmptyField;

    // The one whose turn it is; the Dungeon Master may act for anybody.
    private Combatant? Actor => this.Battle is { Status: BattleStatus.Running } battle ? this.Controlled(battle.Find(battle.CurrentId)) : null;

    public static BoardToken TokenFor(Battle battle, Combatant combatant, bool showsHealth) => new()
    {
        Id = combatant.Id,
        Label = combatant.Name,
        Color = combatant.Color,
        PictureId = combatant.PictureId,
        Cell = combatant.Cell ?? default,
        Size = combatant.Size,
        HealthShare = showsHealth ? Math.Clamp(combatant.HitPoints / (double)Math.Max(1, combatant.MaxHitPoints), 0, 1) : null,
        IsHidden = combatant.IsHidden,
        IsCurrent = combatant.Id == battle.CurrentId,
        IsDown = combatant.IsDown || combatant.IsDead,
        IsDying = combatant is { CharacterId: not null, IsDown: true, IsDead: false, IsStable: false },
        DeathSaveSuccesses = combatant.DeathSaveSuccesses,
        DeathSaveFailures = combatant.DeathSaveFailures,
        IsConcentrating = combatant.ConcentratesOn is not null,
        Conditions = combatant.Conditions,
    };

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

    private bool Controls(Combatant combatant) => this.game.IsDungeonMaster || this.game.OwnHeroes.Any(h => h.Id == combatant.CharacterId);

    private Combatant? Controlled(Combatant? combatant) => combatant is not null && this.Controls(combatant) ? combatant : null;

    private Character? Hero(Combatant? combatant) => combatant?.CharacterId is { } id ? this.game.State.Get<Character>(id) : null;

    private void Rebuild()
    {
        this.version++;
        this.game.Refresh();
    }

    private void Choose(ActionDefinition? next)
    {
        this.action = this.action?.Id == next?.Id ? null : next;
        this.targets.Clear();
        this.spellLevel = next?.SpellLevel ?? 0;
        this.board.AreaCells = [];
        this.Rebuild();
    }

    private Border Feed()
    {
        if (this.Battle is not { } battle)
        {
            return new Border();
        }

        if (this.action is not null && this.Actor?.Actions.Concat(BasicActions.Standard).All(a => a.Id != this.action.Id) != false)
        {
            this.action = null;
            this.targets.Clear();
            this.board.AreaCells = [];
        }

        var possible = this.PossibleTargets(battle);
        this.board.Map = this.Map;
        this.board.Tokens =
        [
            .. battle.Combatants.Where(c => c.Cell is not null).Select(c => TokenFor(battle, c, this.game.IsDungeonMaster || this.Controls(c)) with
            {
                IsTargetable = possible.Contains(c.Id),
                IsSelected = this.targets.Contains(c.Id) || (this.game.IsDungeonMaster && c.Id == this.selectedId),
            }),
        ];
        this.board.ReachableCells = this.CellsInReach(battle);
        return new Border { IsHitTestVisible = false };
    }

    private IReadOnlyCollection<string> PossibleTargets(Battle battle)
    {
        if (this.action is not { Area: null } chosen || this.Actor is not { } actor)
        {
            return [];
        }

        return this.ignoresRules ? [.. battle.Combatants.Select(c => c.Id)] : ActionMenu.For(battle, this.Map, actor).FirstOrDefault(o => o.Action.Id == chosen.Id)?.TargetIds ?? [];
    }

    private void OnHover(Cell? cell)
    {
        if (this.action?.Area is { } area && this.Actor is { Cell: not null } actor && this.Battle is { } battle)
        {
            this.board.AreaCells = cell is { } at ? new Board(battle, this.Map).AreaCells(area, actor, at) : [];
        }
    }

    private async Task OnCellAsync(Cell cell)
    {
        if (this.Actor is not { } actor)
        {
            return;
        }

        if (this.action?.Area is not null)
        {
            await this.UseAsync(actor, [], cell);
        }
        else if (this.action is null && this.board.ReachableCells.Contains(cell))
        {
            await this.game.SendAsync(new MoveCombatant(this.battleId, actor.Id, cell));
        }
    }

    private async Task OnTokenAsync(string id)
    {
        if (this.Battle is not { } battle)
        {
            return;
        }

        if (this.action is { } chosen && this.Actor is { } actor)
        {
            if (chosen.Area is not null && battle.Find(id)?.Cell is { } center)
            {
                await this.UseAsync(actor, [], center);
            }
            else if (this.PossibleTargets(battle).Contains(id))
            {
                if (chosen.MaxTargets <= 1)
                {
                    await this.UseAsync(actor, [id], null);
                    return;
                }

                if (!this.targets.Remove(id) && this.targets.Count < chosen.MaxTargets)
                {
                    this.targets.Add(id);
                }

                this.Rebuild();
            }

            return;
        }

        this.selectedId = id;
        this.Rebuild();
    }

    private async Task UseAsync(Combatant actor, IReadOnlyList<string> on, Cell? cell)
    {
        var chosen = this.action!;
        var outcome = await this.game.SendAsync(new UseAction(this.battleId, actor.Id, chosen.Id, on) { AreaCell = cell, SpellLevel = this.spellLevel, IgnoresRules = this.ignoresRules });
        if (outcome.IsAccepted)
        {
            this.action = null;
            this.targets.Clear();
            this.board.AreaCells = [];
            this.Rebuild();
        }
    }

    private void OnAnimated(object? sender, AnimatedEventArgs e)
    {
        var signal = e.Signal;
        if (signal.BattleId is null || signal.BattleId == this.battleId)
        {
            this.board.Play(signal);
        }
    }

    private Border Bar()
    {
        if (this.Battle is not { } battle)
        {
            return new Border();
        }

        var content = battle.Status switch
        {
            BattleStatus.Initiative => this.InitiativeStep(battle),
            BattleStatus.Running when this.Actor is { } actor => this.Turn(battle, actor),
            BattleStatus.Running => Ui.Row(12, Ui.Heading(Tr($"{battle.Find(battle.CurrentId)?.Name ?? Tr("Somebody")} is acting")), battle.Pending.Count > 0 ? Ui.Soft(Tr("A reaction is possible…")) : null),
            _ => Ui.Soft(Tr("The battle is over.")),
        };
        return new Border { Child = content, Padding = new Thickness(18, 12, 18, 14), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    private UIElement InitiativeStep(Battle battle)
    {
        var missing = battle.Combatants.Where(c => c.Initiative is null).ToList();
        if (!this.game.IsDungeonMaster)
        {
            return Ui.Row(12, Ui.Heading(Tr("Everyone rolls initiative")), Ui.Soft(missing.Count > 0 ? Tr($"Still waiting for {missing.Count}") : Tr("Your Dungeon Master starts any moment")));
        }

        return Ui.Flow(10, [
            Ui.Heading(Tr("Initiative")),
            missing.Exists(c => c.Side != Side.Heroes) ? Ui.Primary(Tr("Roll for the others"), () => this.game.SendAsync(new RollInitiative(battle.Id)), Glyph.Star) : null,
            .. missing.Where(c => c.Side == Side.Heroes).Select(c => Ui.Button(Tr($"Roll for {c.Name}"), () => this.game.SendAsync(new RollInitiative(battle.Id, c.Id)))),
            missing.Count == 0 ? Ui.Primary(Tr("Begin round 1"), () => this.game.SendAsync(new BeginRounds(battle.Id)), Glyph.Play) : Ui.Button(Tr("Begin anyway"), () => this.game.SendAsync(new BeginRounds(battle.Id)), Glyph.Play),
            Ui.Soft(Tr("Drag the tokens to where they should start.")),
        ]);
    }

    private StackPanel Turn(Battle battle, Combatant actor)
    {
        var options = ActionMenu.For(battle, this.Map, actor);
        var head = Ui.Columns("*,Auto", 18,
            Ui.Flow(8, Ui.Column(0, Ui.Display(this.game.IsDungeonMaster ? Tr($"{actor.Name}'s turn") : Tr("Your turn!"), 22, "AccentBrush"), Ui.Soft(Tr($"{actor.HitPoints} of {actor.MaxHitPoints} hit points · AC {actor.ArmorClass}"))).Margin(0, 0, 10, 0),
                Pip(Tr("Action"), actor.Turn.HasAction || actor.Turn.AttacksLeft > 0), Pip(Tr("Bonus action"), actor.Turn.HasBonusAction), Pip(Tr("Reaction"), actor.HasReaction), Pip(Tr($"{actor.Turn.FeetLeft} ft left"), actor.Turn.FeetLeft > 0)),
            Ui.Primary(Tr("End turn"), () =>
            {
                this.Choose(null);
                return this.game.SendAsync(new EndTurn(battle.Id));
            }, Glyph.Check));
        var rows = new[] { (ActionCost.Action, Tr("Action")), (ActionCost.BonusAction, Tr("Bonus action")), (ActionCost.Free, Tr("Free")) }
            .Select(g => (Name: g.Item2, Options: options.Where(o => o.Action.Cost == g.Item1 && o.Action.Trigger == ReactionTrigger.None).ToList()))
            .Where(g => g.Options.Count > 0)
            .Select(g => (UIElement)Ui.Columns("96,*", 8, Ui.Label(g.Name).Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(0, 9), Ui.Flow(6, g.Options.OrderByDescending(o => o.IsAvailable).ThenBy(o => o.Action.Id.StartsWith("basic-", StringComparison.Ordinal)).Select(o => this.Option(battle, actor, o)))));
        var all = Ui.Scroll(Ui.Column(8, rows));
        all.MaxHeight = 190;
        return Ui.Column(10, head, this.Hint(battle, actor), all, this.game.IsDungeonMaster ? this.RuleOverride() : null);
    }

    private CheckBox RuleOverride() => Ui.Tick(Tr("Ignore the rules for this action"), this.ignoresRules, on =>
    {
        this.ignoresRules = on;
        this.Rebuild();
    });

    private List<Cell> CellsInReach(Battle battle)
    {
        if (this.Actor is not { Cell: { } from } actor)
        {
            return [];
        }

        var field = new Board(battle, this.Map);
        if (this.action is not { } chosen)
        {
            return Board.CanMove(actor) ? [.. field.Reachable(actor, actor.Turn.FeetLeft).Keys] : [];
        }

        if (chosen.IsSelfOnly || chosen.Area?.Shape is AreaShape.Cone or AreaShape.Line)
        {
            return [];
        }

        var (columns, rows) = (field.Grid.Columns, field.Grid.Rows);
        return [.. Enumerable.Range(0, columns * rows).Select(i => new Cell(i % columns, i / columns)).Where(c => field.DistanceFeet(from, actor.Size, c, 1) <= chosen.RangeFeet)];
    }

    private Button Option(Battle battle, Combatant actor, ActionOption option)
    {
        var chosen = option.Action;
        var isSelected = this.action?.Id == chosen.Id;
        var isPossible = battle.Pending.Count == 0 && (option.IsAvailable || this.ignoresRules);
        var button = Ui.Button(Read(chosen.Name), async () =>
        {
            if (chosen is { IsSelfOnly: true, Area: null })
            {
                this.action = chosen;
                this.spellLevel = chosen.SpellLevel;
                await this.UseAsync(actor, [actor.Id], null);
                return;
            }

            if (ActionMenu.IsHelpful(chosen) && option.TargetIds.Count == 0 && chosen.Area is null)
            {
                this.action = chosen;
                this.spellLevel = chosen.SpellLevel;
                await this.UseAsync(actor, [], null);
                return;
            }

            this.Choose(chosen);
        }, isSelected ? Glyph.Check : null, isSelected ? "AccentBrush" : "TextBrush");
        button.IsEnabled = isPossible;
        button.BorderBrush = Ui.Brush(isSelected ? "AccentBrush" : "LineBrush");
        var summary = ActionListEditor.Summarize(chosen);
        return button.Tip(string.Join("\n", new[] { summary, option.Reason.Length > 0 ? Tr($"Not now: {Read(option.Reason)}") : string.Empty, chosen.Automation == Automation.Text ? Tr("Your Dungeon Master decides what happens.") : string.Empty, Read(chosen.Text) }.Where(t => t.Length > 0)));
    }

    private UIElement Hint(Battle battle, Combatant actor)
    {
        if (battle.Pending.Count > 0)
        {
            return Ui.Row(10, Ui.Text(Tr($"Waiting for {string.Join(", ", battle.Pending.Select(p => battle.Find(p.ReactorId)?.Name))} to react."), brush: "AccentBrush"), this.game.IsDungeonMaster ? Ui.Button(Tr("Let it pass"), () => this.game.SendAsync(new AnswerReaction(battle.Id, battle.Pending[0].Id, null))) : null);
        }

        if (actor.HitPoints <= 0)
        {
            return Ui.Soft(actor.IsStable ? Tr($"{actor.Name} is down but stable. End the turn.") : Tr($"{actor.Name} is down. Roll the death save, then end the turn."));
        }

        if (this.action is not { } chosen)
        {
            return Ui.Soft(actor.Turn.FeetLeft > 0 && Board.CanMove(actor) ? Tr("Click a glowing cell to move, or choose what you do.") : Tr("Choose what you do, or end the turn."));
        }

        var slots = this.Hero(actor) is { } hero && chosen is { IsSpell: true, SpellLevel: > 0 } ? this.game.SheetOf(hero).Slots.Where(s => s.Level >= chosen.SpellLevel && s.Left > 0).Select(s => s.Level).ToList() : [];
        var guide = GuideFor(chosen);
        var possible = this.PossibleTargets(battle);
        var names = battle.Combatants.Where(c => possible.Contains(c.Id)).Select(c => Ui.Button(c.Name, () => this.OnTokenAsync(c.Id), this.targets.Contains(c.Id) ? Glyph.Check : null)).ToList();
        return Ui.Flow(10, [
            Ui.Text(guide, 15, "AccentBrush", true),
            .. names,
            slots.Count > 1 ? Ui.Choice(slots, this.spellLevel, l => Tr($"Slot level {l}"), l => this.spellLevel = l) : null,
            chosen.MaxTargets > 1 && chosen.Area is null ? Ui.Primary(Tr($"Do it ({this.targets.Count})"), () => this.UseAsync(actor, [.. this.targets], null)).Enabled(this.targets.Count > 0) : null,
            Ui.Button(Tr("Cancel"), () => this.Choose(null)),
        ]);
    }

    // The Dungeon Master's hands: every number, any time.
    private StackPanel Desk()
    {
        if (this.Battle is not { } battle)
        {
            return Ui.Column(0);
        }

        var selected = battle.Find(this.selectedId) ?? battle.Find(battle.CurrentId);
        var bench = battle.Combatants.Where(c => c.Cell is null).ToList();
        return Ui.Column(14,
            Ui.Columns("*,Auto", 8, Ui.Heading(battle.Name), Ui.Button(Tr("End battle"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr("End the battle?"), Tr("The table is cleared. Hit points and conditions stay as they are."), Tr("End it")))
                {
                    await this.game.SendAsync(new EndBattle(battle.Id));
                }
            })),
            battle.Notes.Length > 0 ? Ui.Card(Ui.Rich(battle.Notes, this.game.Open, 13), 10, "PanelRaisedBrush") : null,
            selected is null ? Ui.Soft(Tr("Click a token to change it.")) : this.Hands(battle, selected),
            bench.Count > 0 ? Ui.Label(Tr("Not on the map")) : null,
            bench.Count > 0 ? Ui.Column(4, bench.Select(c => Ui.Button(Tr($"Place {c.Name}"), () => this.game.SendAsync(new MoveCombatant(battle.Id, c.Id, new Cell(0, 0), true))))) : null,
            Ui.Button(Tr("Bring somebody in"), () => this.ReinforceAsync(battle), Glyph.Add),
            Ui.Label(Tr("Everyone")),
            Ui.Column(2, battle.Combatants.OrderByDescending(c => c.Initiative ?? -100).Select(c => Ui.Pick(
                Ui.Columns("*,Auto", 8, Ui.Text(c.Name, 13, c.IsDead || c.IsDown ? "TextSoftBrush" : "TextBrush", c.Id == battle.CurrentId, false), Ui.Soft(c.IsDead ? Tr("dead") : $"{c.HitPoints}/{c.MaxHitPoints}", 12)),
                c.Id == selected?.Id,
                () =>
                {
                    this.selectedId = c.Id;
                    this.Rebuild();
                },
                c.Name))));
    }

    private async Task ReinforceAsync(Battle battle)
    {
        if (await CreaturePicker.ChooseAsync(this.game) is { } creature && this.game.Session.State.Get<Battle>(battle.Id) is { } now)
        {
            var count = now.Combatants.Count(c => c.CreatureId == creature.Id);
            var added = CombatantFactory.From(creature, count > 0 ? $"{creature.Name} {count + 1}" : creature.Name);
            await this.game.SendAsync(new PutDocument(now with { Combatants = [.. now.Combatants, added] }, $"{added.Name} joins the battle"));
            await this.game.SendAsync(new RollInitiative(battle.Id, added.Id));
        }
    }

    private Border Hands(Battle battle, Combatant selected)
    {
        var amount = 5;
        Task Change(Func<ChangeCombatant, ChangeCombatant> edit) => this.game.SendAsync(edit(new ChangeCombatant(battle.Id, selected.Id)));
        var conditions = this.game.Pack.Conditions.Select(c =>
        {
            var isOn = selected.Conditions.Contains(c.Id);
            var button = Ui.Button(Tr(c.Name), () => Change(x => x with { Conditions = isOn ? [.. selected.Conditions.Where(o => o != c.Id)] : [.. selected.Conditions, c.Id] }), ink: isOn ? "DangerBrush" : "TextSoftBrush");
            button.Padding = new Thickness(8, 3, 8, 4);
            return button.Tip(c.Text);
        });
        return Ui.Card(Ui.Column(10,
            Ui.Columns("*,Auto", 6, Ui.Heading(selected.Name), Ui.IconButton(selected.IsHidden ? Glyph.EyeOff : Glyph.Eye, selected.IsHidden ? Tr("Hidden. Click to reveal") : Tr("Visible. Click to hide"), () => Change(x => x with { IsHidden = !selected.IsHidden }))),
            Ui.Text(Tr($"{selected.HitPoints} of {selected.MaxHitPoints} hit points · AC {selected.ArmorClass}"), 13),
            Ui.Meter(selected.HitPoints / (double)Math.Max(1, selected.MaxHitPoints), selected.HitPoints * 4 <= selected.MaxHitPoints ? "DangerBrush" : "SuccessBrush"),
            Ui.Row(6, Ui.Number(amount, n => amount = Math.Max(0, (int)(n ?? 0)), width: 58), Ui.Button(Tr("Damage"), () => Change(x => x with { HitPointChange = -amount })), Ui.Button(Tr("Heal"), () => Change(x => x with { HitPointChange = amount }))),
            Ui.Flow(6,
                Ui.Button(Tr("Takes its turn now"), () => Change(x => x with { TakesTurnNow = true })),
                Ui.Button(Tr("Refresh the turn"), () => Change(x => x with { RestoresTurn = true })),
                Ui.Button(selected.IsDead ? Tr("Bring back") : Tr("Dies"), () => Change(x => x with { IsDead = !selected.IsDead, HitPoints = selected.IsDead ? 1 : 0 })),
                Ui.Button(Tr("Numbers…"), async () =>
                {
                    var hitPoints = selected.HitPoints;
                    var maximum = selected.MaxHitPoints;
                    var armor = selected.ArmorClass;
                    var initiative = selected.Initiative;
                    var form = Ui.Flow(10, Ui.Number(hitPoints, n => hitPoints = (int)(n ?? 0), Tr("Hit points")), Ui.Number(maximum, n => maximum = Math.Max(1, (int)(n ?? 1)), Tr("Maximum")), Ui.Number(armor, n => armor = (int)(n ?? 10), Tr("Armor class")), Ui.Number(initiative, n => initiative = (int?)n, Tr("Initiative"))).At(width: 400);
                    if (await Ask.ShowAsync(selected.Name, form, Tr("Save")))
                    {
                        await Change(x => x with { HitPoints = hitPoints, MaxHitPoints = maximum, ArmorClass = armor, Initiative = initiative });
                    }
                }),
                Ui.Button(Tr("Leaves the battle"), () => Change(x => x with { LeavesBattle = true }))),
            Ui.Flow(4, conditions)), 12, "PanelRaisedBrush");
    }
}
