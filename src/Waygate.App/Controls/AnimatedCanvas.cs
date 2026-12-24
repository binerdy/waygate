using System.Diagnostics;
using Microsoft.UI.Dispatching;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Waygate.App.Theming;
using Windows.Foundation;

namespace Waygate.App.Controls;

public abstract partial class AnimatedCanvas : SKCanvasElement
{
    private const double CalmRate = 30;

    private readonly Stopwatch watch = Stopwatch.StartNew();
    private readonly DispatcherQueueTimer timer;
    private Pace running;

    protected AnimatedCanvas()
    {
        // Without a background Uno finds nothing under the pointer here, so no pointer event would arrive.
        this.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        this.timer = this.DispatcherQueue.CreateTimer();
        this.timer.Interval = TimeSpan.FromSeconds(1 / CalmRate);
        this.timer.Tick += (_, _) => this.Tick();
        this.Loaded += (_, _) =>
        {
            ThemeService.Changed += this.OnThemeChanged;
            this.XamlRoot!.Changed += this.OnRootChanged;
            this.OnThemeChanged();
            this.Update();
        };
        this.Unloaded += (_, _) =>
        {
            ThemeService.Changed -= this.OnThemeChanged;
            if (this.XamlRoot is { } root)
            {
                root.Changed -= this.OnRootChanged;
            }

            this.Update();
        };
    }

    protected double Seconds => this.watch.Elapsed.TotalSeconds;

    protected Pace Pace
    {
        get;
        set
        {
            field = value;
            this.Update();
        }
    }

    protected virtual void Advance()
    {
    }

    protected virtual void OnThemeChanged()
    {
    }

    protected abstract void Paint(SKCanvas canvas, SKSize size);

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (area is { Width: > 1, Height: > 1 })
        {
            this.Paint(canvas, new SKSize((float)area.Width, (float)area.Height));
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        this.OnThemeChanged();
        this.Invalidate();
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => this.Update();

    private void OnRendering(object? sender, object e) => this.Tick();

    private void Tick()
    {
        this.Advance();
        this.Invalidate();
    }

    // Nobody sees a minimized window, so it must not cost anything either.
    private void Update()
    {
        var wanted = this.IsLoaded && this.XamlRoot is { IsHostVisible: true } ? this.Pace : Pace.Still;
        if (wanted == this.running)
        {
            return;
        }

        if (this.running == Pace.Smooth)
        {
            CompositionTarget.Rendering -= this.OnRendering;
        }

        this.timer.Stop();
        this.running = wanted;
        if (wanted == Pace.Smooth)
        {
            CompositionTarget.Rendering += this.OnRendering;
        }
        else if (wanted == Pace.Calm)
        {
            this.timer.Start();
        }
    }
}
