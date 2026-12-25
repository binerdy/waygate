using Microsoft.UI.Input;
using SkiaSharp;
using Waygate.App.Controls.Boards;
using Waygate.App.Theming;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Windows.System;

namespace Waygate.App.Controls;

public sealed partial class BoardCanvas : AnimatedCanvas
{
    private const double DragSlack = 5;
    private const double Edge = 18;

    private readonly BoardScene scene = new();
    private readonly PictureShelf shelf;
    private readonly HashSet<Cell> painted = [];
    private SKSize shownSize;
    private bool isFitWanted = true;
    private bool isUntouched = true;
    private DragMode drag;
    private string? pressedId;
    private Cell? pressedCell;
    private Cell? paintedLast;
    private SKPoint pressedAt;
    private SKPoint draggedTo;

    public BoardCanvas()
    {
        this.shelf = new PictureShelf(this.OnPictureReady);
        this.PointerPressed += this.OnPressed;
        this.PointerMoved += this.OnMoved;
        this.PointerReleased += this.OnReleased;
        this.PointerCaptureLost += (_, _) => this.LetGo();
        this.PointerExited += (_, _) => this.Hover(null, null);
        this.PointerWheelChanged += this.OnWheel;
        this.SizeChanged += (_, _) => this.isFitWanted |= this.isUntouched;
    }

    public event EventHandler<CellEventArgs>? CellTapped;

    public event EventHandler<CellHoverEventArgs>? CellHovered;

    public event EventHandler<TokenEventArgs>? TokenTapped;

    public event EventHandler<TokenDroppedEventArgs>? TokenDropped;

    public event EventHandler<CellsEventArgs>? CellsPainted;

    public GameMap? Map
    {
        get
        {
            return this.scene.Map;
        }

        set
        {
            var before = this.scene.Map;
            this.scene.Map = value;
            if (before?.Id != value?.Id)
            {
                this.scene.PictureId = value?.PictureId;
                this.scene.PictureSize = SKSize.Empty;
                this.isFitWanted = true;
                this.isUntouched = true;
            }

            this.Wake();
        }
    }

    public Func<string, Task<byte[]?>>? PictureLoader
    {
        get
        {
            return this.shelf.Loader;
        }

        set
        {
            this.shelf.Loader = value;
            this.Wake();
        }
    }

    public IReadOnlyList<BoardToken> Tokens
    {
        get;
        set
        {
            field = value ?? [];
            this.scene.Show(field);
            this.Wake();
        }
    }
= [];

    public IReadOnlyCollection<Cell> ReachableCells
    {
        get
        {
            return this.scene.Reachable.Cells;
        }

        set
        {
            this.scene.Reachable = new CellPatch(value ?? []);
            this.Wake();
        }
    }

    public IReadOnlyCollection<Cell> AreaCells
    {
        get
        {
            return this.scene.Area.Cells;
        }

        set
        {
            this.scene.Area = new CellPatch(value ?? []);
            this.Wake();
        }
    }

    public Func<string, bool> MayDrag { get; set; } = _ => false;

    public bool PaintsRectangles { get; set; }

    public bool SeesThroughFog
    {
        get
        {
            return this.scene.SeesThroughFog;
        }

        set
        {
            this.scene.SeesThroughFog = value;
            this.Wake();
        }
    }

    public bool StressesTerrain
    {
        get
        {
            return this.scene.StressesTerrain;
        }

        set
        {
            this.scene.StressesTerrain = value;
            this.Wake();
        }
    }

    public bool ShowsGridEditing
    {
        get
        {
            return this.scene.IsEditing;
        }

        set
        {
            this.scene.IsEditing = value;
            this.Wake();
        }
    }

    public void FitToView()
    {
        this.isFitWanted = this.shownSize.Width < 1 || this.scene.Map is null;
        this.isUntouched = true;
        this.scene.View.Fit(this.scene.Bounds(), this.shownSize, Edge);
        this.Wake();
    }

    public void Play(TableSignal signal, TimeSpan delay = default)
    {
        ArgumentNullException.ThrowIfNull(signal);
        this.Wake();
        this.scene.Play(signal, delay.TotalSeconds);
    }

    protected override void Advance()
    {
        this.scene.Advance(this.Seconds);
        this.Pace = this.WantedPace();
    }

    protected override void Paint(SKCanvas canvas, SKSize size)
    {
        if (this.shownSize != size)
        {
            // What was in the middle stays there.
            this.scene.View.Pan((size.Width - this.shownSize.Width) / 2, (size.Height - this.shownSize.Height) / 2);
            this.shownSize = size;
        }

        if (this.scene.Map is { } map)
        {
            if (this.shelf.SizeOf(map.PictureId) is { IsEmpty: false } picture)
            {
                this.scene.PictureId = map.PictureId;
                this.isFitWanted |= this.isUntouched && this.scene.PictureSize != picture;
                this.scene.PictureSize = picture;
            }
            else if (map.PictureId is null)
            {
                this.scene.PictureId = null;
                this.scene.PictureSize = SKSize.Empty;
            }

            if (this.isFitWanted)
            {
                this.isFitWanted = false;
                this.scene.View.Fit(this.scene.Bounds(), size, Edge);
                this.scene.View.Settle();
            }

            this.scene.View.KeepOn(this.scene.Bounds(), size);
        }

        new BoardPainter(canvas, size, this.scene, this.shelf, ThemeService.Current).Draw();
    }

    private static List<Cell> Line(Cell from, Cell to)
    {
        var steps = Math.Max(1, Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));
        return [.. Enumerable.Range(0, steps + 1).Select(i => new Cell(from.X + (int)Math.Round((to.X - from.X) * i / (double)steps), from.Y + (int)Math.Round((to.Y - from.Y) * i / (double)steps)))];
    }

    private static IEnumerable<Cell> Rectangle(Cell a, Cell b)
    {
        var (left, top) = (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        var columns = Math.Abs(a.X - b.X) + 1;
        return Enumerable.Range(0, columns * (Math.Abs(a.Y - b.Y) + 1)).Select(i => new Cell(left + (i % columns), top + (i / columns)));
    }

    private SKPoint PointOf(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this).Position;
        return new SKPoint((float)point.X, (float)point.Y);
    }

    private Pace WantedPace()
    {
        if (this.scene.IsMoving || this.drag is DragMode.Token or DragMode.Pan)
        {
            return Pace.Smooth;
        }

        return this.scene.IsBreathing ? Pace.Calm : Pace.Still;
    }

    private void OnPictureReady() => this.Wake();

    private void Wake()
    {
        if (this.Pace == Pace.Still)
        {
            this.scene.Resume(this.Seconds);
            this.Pace = Pace.Smooth;
        }

        this.Invalidate();
    }

    private void Hover(Cell? cell, string? tokenId)
    {
        if (this.scene.HoveredId != tokenId)
        {
            this.scene.HoveredId = tokenId;
            this.ProtectedCursor = InputSystemCursor.Create(tokenId is null ? InputSystemCursorShape.Arrow : InputSystemCursorShape.Hand);
            this.Wake();
        }

        if (this.scene.HoveredCell != cell)
        {
            this.scene.HoveredCell = cell;
            this.Wake();
            this.CellHovered?.Invoke(this, new CellHoverEventArgs(cell));
        }
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (this.drag != DragMode.None)
        {
            return;
        }

        var isMain = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
        this.pressedAt = this.PointOf(e);
        this.draggedTo = this.pressedAt;
        this.pressedCell = isMain ? this.scene.CellAt(this.pressedAt) : null;
        this.pressedId = isMain && !this.scene.IsEditing ? this.scene.TokenAt(this.pressedAt)?.Token.Id : null;
        this.drag = isMain ? DragMode.Undecided : DragMode.Pan;
        if (isMain && this.scene.IsEditing)
        {
            this.drag = DragMode.Paint;
            this.PaintTo(this.pressedCell);
        }

        this.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = this.PointOf(e);
        if (this.drag == DragMode.Undecided && SKPoint.Distance(point, this.pressedAt) > DragSlack)
        {
            this.drag = this.pressedId is { } id && this.MayDrag(id) ? DragMode.Token : DragMode.Pan;
        }

        switch (this.drag)
        {
            case DragMode.Pan:
                this.scene.View.Pan(point.X - this.draggedTo.X, point.Y - this.draggedTo.Y);
                this.isUntouched = false;
                this.Wake();
                break;
            case DragMode.Token:
                this.scene.Drag(this.pressedId!, point);
                this.Wake();
                break;
            case DragMode.Paint:
                this.PaintTo(this.scene.CellAt(point));
                break;
        }

        this.draggedTo = point;
        this.Hover(this.scene.CellAt(point), this.scene.IsEditing ? null : this.scene.TokenAt(point)?.Token.Id);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        var (mode, id, cell) = (this.drag, this.pressedId, this.pressedCell);
        var drop = mode == DragMode.Token ? this.scene.Drop() : null;
        IReadOnlyCollection<Cell> cells = [.. this.painted];
        this.LetGo();
        this.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
        if (mode == DragMode.Undecided && id is not null)
        {
            this.TokenTapped?.Invoke(this, new TokenEventArgs(id, (e.KeyModifiers & (VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift)) != 0));
        }
        else if (mode == DragMode.Undecided && cell is { } tapped)
        {
            this.CellTapped?.Invoke(this, new CellEventArgs(tapped));
        }
        else if (drop is { } dropped)
        {
            this.TokenDropped?.Invoke(this, new TokenDroppedEventArgs(dropped.Id, dropped.Cell));
        }
        else if (mode == DragMode.Paint && cells.Count > 0)
        {
            this.CellsPainted?.Invoke(this, new CellsEventArgs(cells));
        }
    }

    private void PaintTo(Cell? cell)
    {
        if (cell is not { } at || at == this.paintedLast)
        {
            return;
        }

        if (this.PaintsRectangles)
        {
            this.painted.Clear();
            this.painted.UnionWith(Rectangle(this.pressedCell ?? at, at));
        }
        else
        {
            // A quick movement skips cells between two pointer events.
            this.painted.UnionWith(Line(this.paintedLast ?? at, at));
        }

        this.paintedLast = at;
        this.scene.Painted = new CellPatch([.. this.painted]);
        this.Wake();
    }

    private void LetGo()
    {
        this.drag = DragMode.None;
        this.pressedId = null;
        this.pressedCell = null;
        this.paintedLast = null;
        this.painted.Clear();
        this.scene.Painted = CellPatch.Empty;
        this.scene.CancelDrag();
        this.Wake();
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        this.scene.View.Zoom(this.PointOf(e), Math.Pow(1.0016, delta));
        this.isUntouched = false;
        this.Wake();
        e.Handled = true;
    }
}
