using SkiaSharp;
using Waygate.App.Controls.Boards;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Moments;

// Moments that concern the whole table: a band across the screen with an emblem and the theme's own particles.
internal sealed class MomentPainter(SKCanvas canvas, SKSize size, ThemePalette palette)
{
    private readonly EffectStyle style = EffectStyle.Of(palette);
    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly SpriteBatch sprites = new();

    public void Draw(Moment moment, double time)
    {
        var share = Ease.Clamp(time / moment.Length);
        if (time <= 0 || share >= 1)
        {
            return;
        }

        if (moment.IsGlow)
        {
            this.DrawEdges(moment, time, share);
            return;
        }

        if (moment.Kind == MomentKind.Round)
        {
            this.DrawTitle(moment, new SKPoint(size.Width / 2, size.Height * 0.2f), Math.Clamp(size.Height * 0.06, 26, 58), time, Strength(share));
            return;
        }

        if (moment.Kind == MomentKind.Turn)
        {
            this.DrawEdges(moment with { Title = string.Empty }, time, share);
            this.DrawTitle(moment, new SKPoint(size.Width / 2, size.Height * 0.24f), Math.Clamp(size.Height * 0.09, 36, 84), time, Strength(share));
            return;
        }

        var strength = Strength(share);
        var center = new SKPoint(size.Width / 2, size.Height * 0.42f);
        var half = Math.Clamp(size.Height * 0.13f, 70, 150);
        this.DrawVeil(moment, strength);
        this.DrawRays(moment, center, half * 4.6, time, strength);
        this.DrawBand(moment, center, half, time, strength);
        this.AddParticles(moment, center, half, time, strength);
        this.sprites.Draw(canvas);
        EmblemPainter.Draw(canvas, moment.Kind, new SKPoint(center.X, center.Y - (half * 1.05f)), half * 0.62f, moment.Tone, this.deep, Ease.Overshoot(Ease.Share(time, 0.1, 0.4)), strength, time);
        this.DrawTitle(moment, new SKPoint(center.X, center.Y + (half * 0.28f)), half * 0.72, time - 0.12, strength);
    }

    private static double Strength(double share) => Math.Min(Ease.Smooth(Ease.Share(share, 0, 0.1)), 1 - Ease.Smooth(Ease.Share(share, 0.8, 0.2)));

    private static SKPoint Spot(SKPoint at, double angle, double reach) => new((float)(at.X + (Math.Cos(angle) * reach)), (float)(at.Y + (Math.Sin(angle) * reach)));

    private void DrawVeil(Moment moment, double strength)
    {
        var depth = moment.Kind is MomentKind.Defeat or MomentKind.LongRest ? 0.6 : 0.34;
        using var paint = new SKPaint { Color = this.deep.ToColor(depth * strength) };
        canvas.DrawRect(SKRect.Create(size), paint);
    }

    private void DrawEdges(Moment moment, double time, double share)
    {
        var beat = moment.Kind switch
        {
            MomentKind.Dying => Math.Pow(Math.Abs(Math.Sin(time * 3.9)), 5) * (1 - share),
            MomentKind.Death => Ease.Bump(share, 0, 1),
            _ => Math.Pow(1 - share, 1.6),
        };
        var center = new SKPoint(size.Width / 2, size.Height / 2);
        using var shader = SKShader.CreateRadialGradient(center, Math.Max(size.Width, size.Height) * 0.62f, [SKColors.Transparent, moment.Tone.ToColor(beat * 0.28), (moment.Tone * 0.7).ToColor(beat * 0.85)], [0.45f, 0.78f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(SKRect.Create(size), paint);
        if (moment.Title.Length > 0)
        {
            this.DrawTitle(moment, new SKPoint(center.X, size.Height * 0.24f), Math.Clamp(size.Height * 0.06, 26, 58), time, Strength(share));
        }
    }

    private void DrawRays(Moment moment, SKPoint center, double reach, double time, double strength)
    {
        if (moment.Kind is not (MomentKind.Victory or MomentKind.LevelUp))
        {
            return;
        }

        using var shader = SKShader.CreateRadialGradient(center, (float)reach, [moment.Tone.ToColor(0.5 * strength), moment.Tone.ToColor(0)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = SKBlendMode.Plus };
        for (var i = 0; i < 14; i++)
        {
            var angle = (i * Math.Tau / 14) + (time * 0.25);
            using var builder = new SKPathBuilder();
            builder.AddPoly([center, Spot(center, angle - 0.09, reach), Spot(center, angle + 0.09, reach)]);
            using var ray = builder.Detach();
            canvas.DrawPath(ray, paint);
        }
    }

    private void DrawBand(Moment moment, SKPoint center, float half, double time, double strength)
    {
        var reach = (float)(size.Width * 0.56 * Ease.Out(Ease.Share(time, 0, 0.35)));
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. this.Edge(center, reach, -half, time), .. this.Edge(center, reach, half, time).Reverse()]);
        using var band = builder.Detach();
        using var fill = SKShader.CreateLinearGradient(new SKPoint(center.X - reach, 0), new SKPoint(center.X + reach, 0), [this.deep.ToColor(0), this.deep.ToColor(0.9 * strength), this.deep.ToColor(0.9 * strength), this.deep.ToColor(0)], [0, 0.22f, 0.78f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = fill };
        canvas.DrawPath(band, paint);
        using var line = SKShader.CreateLinearGradient(new SKPoint(center.X - reach, 0), new SKPoint(center.X + reach, 0), [moment.Tone.ToColor(0), moment.Tone.ToColor(strength), moment.Tone.ToColor(0)], SKShaderTileMode.Clamp);
        paint.Shader = line;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = Math.Max(2, half * 0.035f);
        foreach (var side in new[] { -half, half })
        {
            using var edge = new SKPathBuilder();
            edge.AddPoly([.. this.Edge(center, reach, side, time)], false);
            using var path = edge.Detach();
            canvas.DrawPath(path, paint);
        }
    }

    private IEnumerable<SKPoint> Edge(SKPoint center, float reach, float side, double time) => Enumerable.Range(0, 61).Select(i =>
    {
        var x = center.X - reach + (2 * reach * i / 60);
        var bend = this.style.Ring switch
        {
            RingShape.Wave => 0.07 * Math.Sin((x * 0.018) + (time * 3)),
            RingShape.Rough => 0.025 * Math.Sin(i * 2.7),
            _ => 0,
        };
        return new SKPoint(x, (float)(center.Y + (side * (1 + bend))));
    });

    private void AddParticles(Moment moment, SKPoint center, float half, double time, double strength)
    {
        var chance = new Chance((int)moment.Kind + 40);
        var isNight = moment.Kind == MomentKind.LongRest;
        for (var i = 0; i < 70; i++)
        {
            var share = Ease.Fraction((time * chance.Between(0.25, 0.5)) + chance.Next());
            var x = center.X + (size.Width * 0.46 * chance.Between(-1, 1));
            var sway = Math.Sin((time * 2) + i) * half * 0.12;
            var travel = this.style.Weight > 0 && moment.Kind is not (MomentKind.ShortRest or MomentKind.LongRest) ? share - 0.5 : 0.5 - share;
            var y = center.Y + (half * 2.6 * (isNight ? chance.Between(-1.6, -0.2) : travel));
            var sprite = this.SpriteFor(moment.Kind, i);
            var grain = half * chance.Between(0.14, 0.34) * (moment.Kind == MomentKind.Defeat ? 3 : 1);
            var fade = strength * (isNight ? 0.5 + (0.5 * Math.Sin((time * 3) + (i * 1.7))) : Math.Sin(Math.PI * share));
            this.sprites.Add(sprite, new SKPoint((float)(x + sway), (float)y), grain, 0, Tone.Mix(this.style.Tint, moment.Tone, i % 2 == 0 ? 0.75 : 0.15).ToColor(fade), sprite is Sprite.Star or Sprite.Flame);
        }
    }

    private Sprite SpriteFor(MomentKind kind, int index) => kind switch
    {
        MomentKind.LongRest => Sprite.Star,
        MomentKind.Defeat => Sprite.Puff,
        MomentKind.Victory when this.style.Ring == RingShape.Wave => Sprite.Coin,
        MomentKind.Victory or MomentKind.LevelUp => index % 3 == 0 ? this.style.Ornament : Sprite.Star,
        _ => index % 3 == 0 ? this.style.Spark : this.style.Ornament,
    };

    private void DrawTitle(Moment moment, SKPoint at, double height, double time, double strength)
    {
        if (time <= 0)
        {
            return;
        }

        var grown = Ease.Overshoot(Ease.Share(time, 0, 0.3));
        using var font = Fonts.For(moment.Title, palette.DisplayFont, height, true);
        var width = font.MeasureText(moment.Title);
        var fit = Math.Min(1, size.Width * 0.86f / Math.Max(1, width));
        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.Scale((float)(Math.Max(0.05, grown) * fit));
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, StrokeWidth = (float)(height * 0.12), Color = SKColors.Black.WithAlpha((byte)(200 * strength)) };
        canvas.DrawText(moment.Title, 0, 0, SKTextAlign.Center, font, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = Tone.Mix(moment.Tone, Tone.White, 0.35).ToColor(strength);
        canvas.DrawText(moment.Title, 0, 0, SKTextAlign.Center, font, paint);
        canvas.Restore();
        if (moment.Subtitle.Length == 0)
        {
            return;
        }

        using var small = Fonts.For(moment.Subtitle, Fonts.Reading, Math.Clamp(height * 0.27, 14, 26), true);
        paint.Color = Tone.Of(palette.Text).ToColor(strength * Ease.Share(time, 0.2, 0.3));
        canvas.DrawText(moment.Subtitle, at.X, (float)(at.Y + (height * 0.55)), SKTextAlign.Center, small, paint);
    }
}
