using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Scenery;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls;

public sealed partial class Backdrop : AnimatedCanvas
{
    private const double FadeTime = 0.9;

    private Landscape? landscape;
    private Landscape? former;
    private ThemePalette? shown;
    private bool isWaiting;
    private double changedAt;

    public Backdrop()
    {
        this.IsHitTestVisible = false;
        this.Pace = Pace.Calm;
    }

    public Func<string, Task<byte[]?>>? PictureLoader { get; set; }

    // The picture can arrive later than the look that names it.
    public void Retry()
    {
        if (this.isWaiting)
        {
            this.isWaiting = false;
            this.shown = null;
            this.OnThemeChanged();
        }
    }

    protected override async void OnThemeChanged()
    {
        var palette = ThemeService.Current;
        if (this.shown is { } last && IsSameScene(last, palette))
        {
            return;
        }

        this.shown = palette;
        var content = palette.PictureId is { } id && this.PictureLoader is { } load ? await load(id) : null;
        var next = await Task.Run(() => Landscape.Create(palette, content));
        if (this.shown != palette)
        {
            next.Dispose();
            return;
        }

        this.isWaiting = palette.PictureId is not null && content is null;
        this.former?.Dispose();
        this.former = this.landscape;
        this.landscape = next;
        this.changedAt = this.Seconds;
        this.Invalidate();
    }

    protected override void Paint(SKCanvas canvas, SKSize size)
    {
        var share = Ease.Smooth((this.Seconds - this.changedAt) / FadeTime);
        if (share < 1)
        {
            using var plain = new SKPaint { Color = Tone.Of(ThemeService.Current.StageDeep).ToColor() };
            canvas.DrawRect(SKRect.Create(size), plain);
            this.former?.Draw(canvas, size, this.Seconds);
        }

        if (this.landscape is null)
        {
            return;
        }

        using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * share)) };
        if (share < 1)
        {
            canvas.SaveLayer(layer);
        }

        this.landscape.Draw(canvas, size, this.Seconds);
        if (share < 1)
        {
            canvas.Restore();
        }
    }

    private static bool IsSameScene(ThemePalette a, ThemePalette b) =>
        (a.Id, a.Stage, a.StageDeep, a.Accent, a.PictureId, a.Darkness, a.Animations) == (b.Id, b.Stage, b.StageDeep, b.Accent, b.PictureId, b.Darkness, b.Animations);
}
