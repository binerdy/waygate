using Microsoft.UI.Input;
using SkiaSharp;
using Waygate.App.Controls.Graphs;
using Waygate.App.Theming;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls;

public sealed partial class GraphCanvas : AnimatedCanvas
{
    private const double ClickSlack = 5;
    private const double DoubleClickTime = 0.4;

    private readonly GraphScene scene = new();
    private SKSize shownSize;
    private double last;
    private bool isFitWanted = true;
    private string? pressedId;
    private SKPoint pressedAt;
    private SKPoint draggedTo;
    private bool isPressed;
    private bool isDragging;
    private string? clickedId;
    private double clickedAt = double.MinValue;

    public GraphCanvas()
    {
        this.PointerPressed += this.OnPressed;
        this.PointerMoved += this.OnMoved;
        this.PointerReleased += this.OnReleased;
        this.PointerCaptureLost += (_, _) => this.LetGo();
        this.PointerExited += (_, _) => this.Hover(null);
        this.PointerWheelChanged += this.OnWheel;
    }

    public event EventHandler<NodeEventArgs>? NodeInvoked;

    public event EventHandler<NodeEventArgs>? NodeOpened;

    public CampaignGraph Graph
    {
        get;
        set
        {
            field = value ?? new CampaignGraph([], []);
            this.scene.Show(field);
            this.Wake();
        }
    }
= new([], []);

    public string? SelectedId
    {
        get
        {
            return this.scene.SelectedId;
        }

        set
        {
            this.scene.SelectedId = value;
            this.Reveal(value);
            this.Wake();
        }
    }

    public IReadOnlySet<string> Fresh
    {
        get
        {
            return this.scene.Fresh;
        }

        set
        {
            this.scene.Fresh = value;
            this.Wake();
        }
    }

    public void Focus(string id)
    {
        const double Readable = 1.25;
        if (this.scene.Layout.Find(id) is not { } body || this.shownSize.Width < 1)
        {
            return;
        }

        this.isFitWanted = false;
        this.scene.View.Show(body.X, body.Y, Readable, this.shownSize);
        this.Wake();
    }

    public void FitToView()
    {
        this.isFitWanted = this.shownSize.Width < 1;
        this.scene.Fit(this.shownSize);
        this.Wake();
    }

    protected override void Advance()
    {
        var now = this.Seconds;
        this.scene.Advance(Math.Clamp(now - this.last, 0, 0.05));
        this.last = now;
        this.Pace = this.scene.IsLive ? Pace.Smooth : Pace.Still;
    }

    protected override void Paint(SKCanvas canvas, SKSize size)
    {
        this.shownSize = size;
        if (this.isFitWanted && this.scene.Layout.Bodies.Count > 0)
        {
            this.isFitWanted = false;
            this.scene.Fit(size);
            this.scene.View.Settle();
        }

        new GraphPainter(canvas, size, this.scene, ThemeService.Current).Draw();
    }

    private SKPoint PointOf(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this).Position;
        return new SKPoint((float)point.X, (float)point.Y);
    }

    private void Wake()
    {
        if (this.Pace == Pace.Still)
        {
            this.last = this.Seconds;
            this.Pace = Pace.Smooth;
        }

        this.Invalidate();
    }

    private void Reveal(string? id)
    {
        if (this.scene.Layout.Find(id) is not { } body || this.shownSize.Width < 1)
        {
            return;
        }

        var at = this.scene.View.ToScreen(body.X, body.Y);
        if (at.X < 0 || at.Y < 0 || at.X > this.shownSize.Width || at.Y > this.shownSize.Height)
        {
            this.scene.View.Center(body.X, body.Y, this.shownSize);
        }
    }

    private void Hover(string? id)
    {
        if (this.isPressed || !this.scene.Hover(id))
        {
            return;
        }

        this.ProtectedCursor = InputSystemCursor.Create(id is null ? InputSystemCursorShape.Arrow : InputSystemCursorShape.Hand);
        this.Wake();
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        this.pressedAt = this.PointOf(e);
        this.draggedTo = this.pressedAt;
        this.pressedId = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? this.scene.HitTest(this.pressedAt) : null;
        this.isPressed = this.CapturePointer(e.Pointer);
        this.isDragging = false;
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = this.PointOf(e);
        if (!this.isPressed)
        {
            this.Hover(this.scene.HitTest(point));
            return;
        }

        this.isDragging |= SKPoint.Distance(point, this.pressedAt) > ClickSlack;
        if (!this.isDragging)
        {
            return;
        }

        if (this.scene.Layout.Find(this.pressedId) is { } body)
        {
            var world = this.scene.View.ToWorld(point);
            body.IsHeld = true;
            body.X = world.X;
            body.Y = world.Y;
            this.scene.Layout.Stir(0.22);
        }
        else
        {
            this.scene.View.Pan(point.X - this.draggedTo.X, point.Y - this.draggedTo.Y);
        }

        this.draggedTo = point;
        this.Wake();
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        var id = this.isPressed && !this.isDragging ? this.pressedId : null;
        this.LetGo();
        this.ReleasePointerCapture(e.Pointer);
        if (id is null)
        {
            return;
        }

        var isSecond = this.clickedId == id && this.Seconds - this.clickedAt < DoubleClickTime;
        this.clickedId = isSecond ? null : id;
        this.clickedAt = this.Seconds;
        if (isSecond)
        {
            this.NodeOpened?.Invoke(this, new NodeEventArgs(id));
        }
        else
        {
            this.NodeInvoked?.Invoke(this, new NodeEventArgs(id));
        }
    }

    private void LetGo()
    {
        if (this.scene.Layout.Find(this.pressedId) is { } body)
        {
            body.IsHeld = false;
        }

        this.pressedId = null;
        this.isPressed = false;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        this.scene.View.Zoom(this.PointOf(e), Math.Pow(1.0016, delta));
        this.Wake();
        e.Handled = true;
    }
}
