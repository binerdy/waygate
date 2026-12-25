using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class BattleView : UserControl
{
    private const int DeskWidth = 312;

    private readonly GameContext game;
    private readonly SignalPlayer signals;
    private readonly BattlePlan plan;
    private readonly BoardCanvas board;
    private readonly ActionPanel panel;
    private readonly Border notice;
    private readonly DispatcherTimer fading = new() { Interval = TimeSpan.FromSeconds(3) };
    private IReadOnlyDictionary<Cell, int> steps = new Dictionary<Cell, int>();

    public BattleView(GameContext game, SignalPlayer signals, string battleId)
    {
        this.game = game;
        this.signals = signals;
        this.plan = new BattlePlan(game, battleId, this.Say);
        this.board = new BoardCanvas { PictureLoader = game.PictureBytesAsync, MayDrag = this.MayDrag, SeesThroughFog = game.IsDungeonMaster };
        this.board.CellTapped += async (_, e) => await Ui.RunAsync(null, () => this.OnCellAsync(e.Cell));
        this.board.CellHovered += (_, e) => this.OnHover(e.Cell);
        this.board.TokenTapped += async (_, e) => await Ui.RunAsync(null, () => this.OnTokenAsync(e.TokenId, e.IsAdding));
        this.board.TokenDropped += async (_, e) => await Ui.RunAsync(null, () => this.OnDropAsync(e.TokenId, e.Cell));
        this.panel = new ActionPanel(this.plan, id => this.OnTokenAsync(id, false));
        this.notice = new Border { Padding = new Thickness(16, 8, 16, 9), CornerRadius = new CornerRadius(18), Background = Ui.Brush("PanelRaisedBrush"), BorderBrush = Ui.Brush("AccentBrush"), BorderThickness = new Thickness(1), IsHitTestVisible = false, Opacity = 0 };
        this.notice.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom).Margin(16, 0, 16, 18);
        this.fading.Tick += (_, _) => this.Hush();
        this.Loaded += (_, _) =>
        {
            this.signals.Animated += this.OnAnimated;
            this.board.FitToView();
        };
        this.Unloaded += (_, _) =>
        {
            this.signals.Animated -= this.OnAnimated;
            this.fading.Stop();
        };
        var feed = new Live(game, () => LiveKey.Of(this.plan.Battle, this.plan.Map, this.plan.Version), this.Feed);
        var tools = Ui.Columns("Auto,*", 6, Ui.IconButton(Glyph.Fit, Tr("Show the whole field"), this.board.FitToView, "TextBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top), game.IsDungeonMaster ? new FogTools(game, this.board, () => game.State.Get<GameMap>(this.plan.Battle?.MapId), this.AroundHeroes).Align(HorizontalAlignment.Left, VerticalAlignment.Top) : null);
        var field = Ui.Rows("*,Auto", 0, Ui.Layers(this.board, feed, tools.Align(HorizontalAlignment.Stretch, VerticalAlignment.Top).Margin(10, 10, 10), this.notice), this.panel);
        this.Content = game.IsDungeonMaster
            ? Ui.Columns($"*,{DeskWidth}", 0, field, new Border { Child = Ui.Scroll(new BattleDesk(this.plan), 14), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) })
            : field;
    }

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
        IsHero = combatant.CharacterId is not null,
        IsDown = combatant.IsDown || combatant.IsDead,
        IsDying = combatant is { CharacterId: not null, IsDown: true, IsDead: false, IsStable: false },
        IsStable = combatant is { CharacterId: not null, IsDead: false, IsStable: true },
        DeathSaveSuccesses = combatant.DeathSaveSuccesses,
        DeathSaveFailures = combatant.DeathSaveFailures,
        IsConcentrating = combatant.ConcentratesOn is not null,
        Conditions = combatant.Conditions,
    };

    // Whoever still hides is left out: announcing the victory must not give them away.
    public static bool IsWon(Battle battle)
    {
        ArgumentNullException.ThrowIfNull(battle);
        var seen = battle.Combatants.Where(c => c is { Side: Side.Foes, IsHidden: false }).ToList();
        return seen.Count > 0 && seen.TrueForAll(c => c.IsDown || c.IsDead);
    }

    private static IEnumerable<Cell> Around(Cell cell, int reach) =>
        Enumerable.Range(0, (2 * reach) + 1).SelectMany(x => Enumerable.Range(0, (2 * reach) + 1).Select(y => new Cell(cell.X - reach + x, cell.Y - reach + y)));

    private static string TurnOf(Battle battle) => battle.Status == BattleStatus.Initiative ? Tr("Everyone rolls initiative first.") : Tr($"It is not your turn yet. {battle.Find(battle.CurrentId)?.Name ?? Tr("Somebody")} is acting.");

    private IReadOnlyList<Cell> AroundHeroes() => [.. (this.plan.Battle?.Combatants ?? []).Where(c => c is { CharacterId: not null, Cell: not null }).SelectMany(c => Around(c.Cell!.Value, 4))];

    private bool MayDrag(string id) => this.game.IsDungeonMaster || (this.plan.Battle?.Find(id) is { } combatant && this.plan.IsOwn(combatant));

    private void Say(string text)
    {
        this.notice.Child = Ui.Text(text, 14).At(maxWidth: 560);
        this.notice.Opacity = 1;
        this.fading.Stop();
        this.fading.Start();
    }

    private void Hush()
    {
        this.fading.Stop();
        this.notice.Opacity = 0;
    }

    private Border Feed()
    {
        if (this.plan.Battle is not { } battle)
        {
            return new Border();
        }

        if (this.plan.Follow(battle) || this.plan.Action?.Area is null)
        {
            this.board.AreaCells = [];
        }

        var fog = new Fog(this.plan.Map);
        var possible = this.plan.PossibleTargets(battle);
        this.board.Map = this.plan.Map;
        this.board.Tokens =
        [
            .. battle.Combatants.Where(c => c.Cell is not null).Select(c => TokenFor(battle, fog.Shroud(c), this.plan.Controls(c)) with
            {
                IsTargetable = possible.Contains(c.Id),
                IsSelected = this.plan.Targets.Contains(c.Id) || this.plan.Picked.Contains(c.Id),
            }),
        ];
        this.board.ReachableCells = this.CellsInReach(battle);
        return new Border { IsHitTestVisible = false };
    }

    private IReadOnlyCollection<Cell> CellsInReach(Battle battle)
    {
        this.steps = new Dictionary<Cell, int>();
        if (this.plan.Actor is not { Cell: { } from } actor)
        {
            return [];
        }

        var field = new Board(battle, this.plan.Map);
        if (this.plan.Action is not { } chosen)
        {
            this.steps = Board.CanMove(actor) ? field.Reachable(actor, actor.Turn.FeetLeft) : this.steps;
            return [.. this.steps.Keys];
        }

        if (chosen.IsSelfOnly || chosen.Area?.Shape is AreaShape.Cone or AreaShape.Line)
        {
            return [];
        }

        var (columns, rows) = (field.Grid.Columns, field.Grid.Rows);
        return [.. Enumerable.Range(0, columns * rows).Select(i => new Cell(i % columns, i / columns)).Where(c => field.DistanceFeet(from, actor.Size, c, 1) <= chosen.RangeFeet)];
    }

    private void OnHover(Cell? cell)
    {
        if (this.plan.Action?.Area is { } area && this.plan.Actor is { Cell: not null } actor && this.plan.Battle is { } battle)
        {
            this.board.AreaCells = cell is { } at ? new Board(battle, this.plan.Map).AreaCells(area, actor, at) : [];
        }

        this.panel.Whisper(cell is { } to && this.steps.TryGetValue(to, out var feet) && feet > 0 ? this.CostOf(to, feet) : null);
    }

    private string CostOf(Cell to, int feet) => this.plan.Map.DifficultTerrain.Contains(to)
        ? Tr($"{feet} ft to get there. The ground is difficult, every step counts double.")
        : Tr($"{feet} ft to get there.");

    private async Task OnCellAsync(Cell cell)
    {
        if (this.plan.Battle is not { Status: BattleStatus.Running } battle)
        {
            return;
        }

        if (this.plan.Actor is not { } actor)
        {
            this.plan.Explain(TurnOf(battle));
        }
        else if (this.plan.Action is { } chosen)
        {
            if (chosen.Area is not null)
            {
                await this.plan.UseAsync(chosen, [], cell);
                return;
            }

            this.plan.Explain(Tr($"{Read(chosen.Name)} needs a target: click a glowing one, or cancel."));
        }
        else if (actor.Cell != cell)
        {
            await this.WalkAsync(battle, actor, cell);
        }
    }

    private async Task OnDropAsync(string id, Cell cell)
    {
        if (this.game.IsDungeonMaster)
        {
            await this.game.SendAsync(new MoveCombatant(this.plan.BattleId, id, cell, true));
        }
        else if (this.plan.Battle is { Status: BattleStatus.Running } battle && this.plan.Actor is { } actor && actor.Id == id)
        {
            await this.WalkAsync(battle, actor, cell);
        }
        else if (this.plan.Battle is { } waiting)
        {
            this.plan.Explain(TurnOf(waiting));
        }
    }

    private Task WalkAsync(Battle battle, Combatant actor, Cell cell)
    {
        if (this.ObstacleTo(battle, actor, cell) is not { } obstacle)
        {
            return this.game.SendAsync(new MoveCombatant(this.plan.BattleId, actor.Id, cell));
        }

        this.plan.Explain(obstacle);
        return Task.CompletedTask;
    }

    private string? ObstacleTo(Battle battle, Combatant actor, Cell cell)
    {
        const int Anywhere = 2000;
        if (battle.Pending.Count > 0)
        {
            return Tr("Somebody still has to answer a reaction.");
        }

        if (!Board.CanMove(actor))
        {
            return Tr($"{actor.Name} cannot move right now.");
        }

        var field = new Board(battle, this.plan.Map);
        if (field.Reachable(actor, actor.Turn.FeetLeft).ContainsKey(cell))
        {
            return null;
        }

        if (actor.Turn.FeetLeft <= 0)
        {
            return Tr("Your movement is used up for this turn.");
        }

        return field.Reachable(actor, Anywhere).TryGetValue(cell, out var feet)
            ? Tr($"Too far: {feet} ft to get there, you have {actor.Turn.FeetLeft} ft left.")
            : Tr("There is no way to that place.");
    }

    private async Task OnTokenAsync(string id, bool isAdding)
    {
        if (this.plan.Battle is not { } battle || battle.Find(id) is not { } target)
        {
            return;
        }

        if (this.plan.Action is not { } chosen || this.plan.Actor is not { } actor)
        {
            if (this.game.IsDungeonMaster)
            {
                this.plan.Pick(id, isAdding);
            }
            else
            {
                string[] state = [target.Name, .. target.Health.Length > 0 ? [Read(target.Health)] : Array.Empty<string>(), .. target.Conditions.Select(ConditionNames.Of)];
                this.plan.Explain(string.Join(" · ", state));
            }

            return;
        }

        if (chosen.Area is not null && target.Cell is { } center)
        {
            await this.plan.UseAsync(chosen, [], center);
        }
        else if (!this.plan.PossibleTargets(battle).Contains(id))
        {
            this.plan.Explain(this.WhyNot(battle, actor, target, chosen));
        }
        else if (chosen.MaxTargets <= 1)
        {
            await this.plan.UseAsync(chosen, [id], null);
        }
        else
        {
            if (!this.plan.Targets.Remove(id) && this.plan.Targets.Count < chosen.MaxTargets)
            {
                this.plan.Targets.Add(id);
            }

            this.plan.Rebuild();
        }
    }

    private string WhyNot(Battle battle, Combatant actor, Combatant target, ActionDefinition chosen)
    {
        var feet = new Board(battle, this.plan.Map).DistanceFeet(actor, target);
        var reach = chosen.LongRangeFeet ?? chosen.RangeFeet;
        return feet > reach && !target.IsDead
            ? Tr($"Too far: {target.Name} is {feet} ft away, {Read(chosen.Name)} reaches {reach} ft.")
            : Tr($"{Read(chosen.Name)} cannot be aimed at {target.Name}.");
    }

    private void OnAnimated(object? sender, AnimatedEventArgs e)
    {
        var signal = e.Signal;
        if (signal.BattleId is null || signal.BattleId == this.plan.BattleId)
        {
            this.board.Play(signal);
        }
    }
}
