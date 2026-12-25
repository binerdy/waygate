using SkiaSharp;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed class BoardScene
{
    private const double Patience = 1.5;

    private readonly Dictionary<string, TokenView> views = [];
    private List<TokenView> ordered = [];
    private (string Id, double X, double Y)? dragged;

    public Viewport View { get; } = new(0.04, 8);

    public GameMap? Map
    {
        get;
        set
        {
            this.Walls = Reuse(this.Walls, field?.Walls, value?.Walls);
            this.Terrain = Reuse(this.Terrain, field?.DifficultTerrain, value?.DifficultTerrain);
            this.Uncovered = Reuse(this.Uncovered, field?.Uncovered, value?.Uncovered);
            field = value;
        }
    }

    // While the picture of a new state of the fog is on its way, the one before stays.
    public string? PictureId { get; set; }

    public SKSize PictureSize { get; set; }

    public CellPatch Walls { get; private set; } = CellPatch.Empty;

    public CellPatch Terrain { get; private set; } = CellPatch.Empty;

    public CellPatch Uncovered { get; private set; } = CellPatch.Empty;

    public bool SeesThroughFog { get; set; }

    public CellPatch Reachable { get; set; } = CellPatch.Empty;

    public CellPatch Area { get; set; } = CellPatch.Empty;

    public CellPatch Painted { get; set; } = CellPatch.Empty;

    public Cell? HoveredCell { get; set; }

    public string? HoveredId { get; set; }

    public bool StressesTerrain { get; set; }

    public bool IsEditing { get; set; }

    public double Now { get; private set; }

    public BoardTimeline Timeline { get; } = new();

    public IReadOnlyList<TokenView> Tokens => this.ordered;

    public MapGrid Grid => this.Map?.Grid ?? new MapGrid();

    public string? DraggedId => this.dragged?.Id;

    public bool IsMoving => this.Timeline.IsBusy || this.View.IsMoving || this.ordered.Exists(v => !IsAtRest(v));

    // Something on the board pulses, so it has to be redrawn even when nothing moves.
    public bool IsBreathing => !this.Area.IsEmpty || !this.Reachable.IsEmpty || this.ordered.Exists(v => v.Token.IsCurrent || v.Token.IsTargetable || AuraPainter.Has(v.Token));

    public void Show(IReadOnlyList<BoardToken> tokens)
    {
        var ids = tokens.Select(t => t.Id).ToHashSet();
        foreach (var gone in this.views.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            this.views.Remove(gone);
        }

        foreach (var token in tokens)
        {
            if (!this.views.TryGetValue(token.Id, out var view))
            {
                this.views[token.Id] = new TokenView(token);
                continue;
            }

            if (view.Token.Cell != token.Cell)
            {
                view.Waiting = null;
            }

            view.Token = token;
        }

        this.ordered = [.. tokens.DistinctBy(t => t.Id).Select(t => this.views[t.Id])];
    }

    public TokenView? Find(string? id) => id is not null && this.views.TryGetValue(id, out var view) ? view : null;

    // After a pause without drawing, time must not run through what is played next.
    public void Resume(double now) => this.Now = now;

    public void Play(TableSignal signal, double delay) => this.Timeline.Add(signal, this.Now + delay);

    public void Advance(double now)
    {
        var step = Math.Clamp(now - this.Now, 0, 0.05);
        this.Now = now;
        this.View.Advance(step);
        foreach (var view in this.ordered)
        {
            this.Move(view, step);
            view.Health = Approach(view.Health, view.Token.HealthShare ?? 1, step * 5);
            view.Presence = Approach(view.Presence, 1, step * 9);
            view.Fall = Approach(view.Fall, view.Token.IsDown ? 1 : 0, step * 5);
        }

        this.Timeline.Clean(now);
    }

    public SKRect Bounds()
    {
        var grid = this.Grid;
        var cells = SKRect.Create((float)grid.OffsetX, (float)grid.OffsetY, (float)(grid.Columns * grid.CellSize), (float)(grid.Rows * grid.CellSize));
        return this.PictureSize.IsEmpty ? cells : SKRect.Union(cells, SKRect.Create(this.PictureSize));
    }

    public SKPoint CellToScreen(double column, double row) => this.View.ToScreen(this.Grid.OffsetX + (column * this.Grid.CellSize), this.Grid.OffsetY + (row * this.Grid.CellSize));

    public Cell? CellAt(SKPoint screen)
    {
        if (this.Map is null)
        {
            return null;
        }

        var world = this.View.ToWorld(screen);
        var cell = new Cell((int)Math.Floor((world.X - this.Grid.OffsetX) / this.Grid.CellSize), (int)Math.Floor((world.Y - this.Grid.OffsetY) / this.Grid.CellSize));
        return this.Grid.Contains(cell) ? cell : null;
    }

    public TokenView? TokenAt(SKPoint screen)
    {
        var world = this.View.ToWorld(screen);
        var column = (world.X - this.Grid.OffsetX) / this.Grid.CellSize;
        var row = (world.Y - this.Grid.OffsetY) / this.Grid.CellSize;
        return this.ordered
            .Where(v => Math.Pow(v.CenterX - column, 2) + Math.Pow(v.CenterY - row, 2) < Math.Pow(v.Token.Size * 0.5, 2))
            .OrderBy(v => v.Token.IsMarker)
            .ThenBy(v => v.Token.Size)
            .ThenBy(v => v.Token.IsDown)
            .FirstOrDefault();
    }

    public void Drag(string id, SKPoint screen)
    {
        if (this.Find(id) is not { } view)
        {
            return;
        }

        var world = this.View.ToWorld(screen);
        var x = ((world.X - this.Grid.OffsetX) / this.Grid.CellSize) - (view.Token.Size / 2.0);
        var y = ((world.Y - this.Grid.OffsetY) / this.Grid.CellSize) - (view.Token.Size / 2.0);
        this.dragged = (id, x, y);
    }

    public Cell? DropCell()
    {
        if (this.dragged is not { } drag || this.Find(drag.Id) is not { } view)
        {
            return null;
        }

        var cell = new Cell((int)Math.Round(drag.X), (int)Math.Round(drag.Y));
        return this.Grid.Contains(cell, view.Token.Size) ? cell : null;
    }

    public (string Id, Cell Cell)? Drop()
    {
        var cell = this.DropCell();
        var view = this.Find(this.dragged?.Id);
        this.dragged = null;
        if (cell is not { } at || view is null || view.Token.Cell == at)
        {
            return null;
        }

        view.Waiting = (at.X, at.Y, this.Now + Patience);
        return (view.Token.Id, at);
    }

    public void CancelDrag() => this.dragged = null;

    private static CellPatch Reuse(CellPatch patch, IReadOnlyList<Cell>? before, IReadOnlyList<Cell>? after) => ReferenceEquals(before, after) ? patch : new CellPatch(after ?? []);

    private static bool IsAtRest(TokenView view) =>
        view.Waiting is null && Math.Abs(view.X - view.Token.Cell.X) < 1e-9 && Math.Abs(view.Y - view.Token.Cell.Y) < 1e-9 && view.Presence >= 1 &&
        Math.Abs(view.Health - (view.Token.HealthShare ?? 1)) < 1e-9 && Math.Abs(view.Fall - (view.Token.IsDown ? 1 : 0)) < 1e-9;

    private static double Approach(double value, double goal, double step) => value < goal ? Math.Min(goal, value + step) : Math.Max(goal, value - step);

    private static (double X, double Y) Along(IReadOnlyList<Cell> path, double share)
    {
        if (path.Count == 1)
        {
            return (path[0].X, path[0].Y);
        }

        var at = Math.Clamp(share, 0, 1) * (path.Count - 1);
        var index = Math.Min((int)at, path.Count - 2);
        return (Ease.Lerp(path[index].X, path[index + 1].X, at - index), Ease.Lerp(path[index].Y, path[index + 1].Y, at - index));
    }

    private void Move(TokenView view, double step)
    {
        if (this.dragged is { } drag && drag.Id == view.Token.Id)
        {
            (view.X, view.Y) = (drag.X, drag.Y);
            return;
        }

        if (this.Timeline.MoveOf(view.Token.Id) is { } walk)
        {
            this.Walk(view, walk);
            return;
        }

        if (view.Waiting is { } waiting && waiting.Until < this.Now)
        {
            view.Waiting = null;
        }

        var goalX = view.Waiting?.X ?? view.Token.Cell.X;
        var goalY = view.Waiting?.Y ?? view.Token.Cell.Y;
        var share = 1 - Math.Exp(-step * 13);
        view.X = Ease.Lerp(view.X, goalX, share);
        view.Y = Ease.Lerp(view.Y, goalY, share);
        if (Math.Abs(view.X - goalX) + Math.Abs(view.Y - goalY) < 0.01)
        {
            view.X = goalX;
            view.Y = goalY;
        }
    }

    private void Walk(TokenView view, BoardEffect walk)
    {
        if (this.Now < walk.Start)
        {
            return;
        }

        var share = walk.ShareAt(this.Now);
        (view.X, view.Y) = Along(walk.Path, Ease.Lerp(share, Ease.Smooth(share), 0.7));
        view.Waiting = view.Token.Cell == walk.Path[^1] ? null : (walk.Path[^1].X, walk.Path[^1].Y, walk.End + Patience);
    }
}
