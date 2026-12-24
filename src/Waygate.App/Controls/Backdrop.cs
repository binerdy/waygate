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
    private string? shownId;
    private double changedAt;

    public Backdrop()
    {
        this.IsHitTestVisible = false;
        this.Pace = Pace.Calm;
    }

    protected override async void OnThemeChanged()
    {
        var palette = ThemeService.Current;
        if (this.shownId == palette.Id)
        {
            return;
        }

        this.shownId = palette.Id;
        var next = await Task.Run(() => Landscape.Create(palette));
        if (this.shownId == palette.Id)
        {
            this.former = this.landscape;
            this.landscape = next;
            this.changedAt = this.Seconds;
        }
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
}
