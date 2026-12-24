using System.Globalization;
using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed class EffectPainter(SKCanvas canvas, BoardScene scene, ThemePalette palette)
{
    private const double Reach = 0.75;

    private static readonly Tone Steel = new(0.93, 0.96, 1);
    private static readonly Tone Dust = new(0.62, 0.55, 0.47);

    private readonly SpriteBatch sprites = new();
    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly float unit = (float)(scene.Grid.CellSize * scene.View.Scale);

    public void DrawBelow()
    {
        foreach (var effect in scene.Timeline.Effects.Where(e => e.IsActive(scene.Now)))
        {
            if (effect.Kind == SignalKind.Move)
            {
                this.DrawTrail(effect);
            }
            else if (scene.Find(effect.TargetId) is { } view)
            {
                this.DrawRing(effect, view);
            }
        }

        this.sprites.Draw(canvas);
    }

    public void DrawAbove()
    {
        var active = scene.Timeline.Effects.Where(e => e.IsActive(scene.Now)).ToList();
        foreach (var effect in active)
        {
            if (scene.Find(effect.TargetId) is not { } target)
            {
                continue;
            }

            if (effect.Kind is SignalKind.Strike or SignalKind.Miss)
            {
                this.DrawStrike(effect, target);
            }
            else if (effect.Kind is SignalKind.Damage or SignalKind.Heal or SignalKind.Down)
            {
                this.AddBurst(effect, target);
            }
        }

        this.sprites.Draw(canvas);
        foreach (var effect in active)
        {
            if (scene.Find(effect.TargetId) is { } target)
            {
                this.DrawWords(effect, target);
            }
        }
    }

    private static SKPath Crescent(double size, double from, double to)
    {
        const int Parts = 14;
        var outer = new List<SKPoint>();
        var inner = new List<SKPoint>();
        for (var i = 0; i <= Parts; i++)
        {
            var share = i / (double)Parts;
            var angle = Ease.Lerp(from, to, share);
            var thickness = 0.3 * Math.Sin(Math.PI * Math.Pow(share, 1.6));
            outer.Add(Spot(1.12, angle));
            inner.Add(Spot(1.12 - thickness, angle));
        }

        inner.Reverse();
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. outer, .. inner]);
        return builder.Detach();

        SKPoint Spot(double radius, double angle) => new((float)(((Math.Cos(angle) * radius) - 0.35) * size), (float)(Math.Sin(angle) * radius * size));
    }

    private SKPoint CenterOf(TokenView view) => scene.CellToScreen(view.CenterX, view.CenterY);

    private void DrawTrail(BoardEffect walk)
    {
        if (scene.Find(walk.SourceId) is not { } view || walk.Path.Count < 2)
        {
            return;
        }

        var share = walk.ShareAt(scene.Now);
        var fade = 1 - Ease.Share(share, 0.75, 0.25);
        var steps = (walk.Path.Count - 1) * 3;
        var tone = Tone.Mix(this.accent, Tone.White, 0.35);
        var half = view.Token.Size / 2.0;
        for (var i = 0; i <= steps; i++)
        {
            var at = i / 3.0;
            var index = Math.Min((int)at, walk.Path.Count - 2);
            var x = Ease.Lerp(walk.Path[index].X, walk.Path[index + 1].X, at - index) + half;
            var y = Ease.Lerp(walk.Path[index].Y, walk.Path[index + 1].Y, at - index) + half;
            var isAhead = at / (walk.Path.Count - 1) > share;
            var spot = scene.CellToScreen(x, y);
            var strength = fade * (isAhead ? 1 : 0.4);
            this.sprites.Add(Sprite.Drop, spot, this.unit * 0.42, 0, this.deep.ToColor(strength * 0.75), false);
            this.sprites.Add(Sprite.Drop, spot, this.unit * 0.3, 0, tone.ToColor(strength), false);
        }

        var chance = new Chance(walk.Path.Count);
        for (var i = 0; i < walk.Path.Count - 1; i++)
        {
            var age = (share * (walk.Path.Count - 1)) - i - 0.4;
            if (age is > 0 and < 2.5)
            {
                var spot = scene.CellToScreen(walk.Path[i].X + half + chance.Between(-0.2, 0.2), walk.Path[i].Y + half + 0.3);
                this.sprites.Add(Sprite.Puff, spot, this.unit * view.Token.Size * (0.35 + (0.22 * age)), i, Dust.ToColor(0.6 * (1 - (age / 2.5))), false);
            }
        }
    }

    private void DrawRing(BoardEffect effect, TokenView view)
    {
        (Tone Tone, double Reach, double Strength) ring = effect.Kind switch
        {
            SignalKind.Damage => (DamageTone.Of(effect.Text), 0.55, 0.8),
            SignalKind.Heal => (DamageTone.Heal, 0.5, 0.9),
            SignalKind.Down => (this.deep, 0.9, 0.9),
            SignalKind.Condition => (new Tone(0.75, 0.55, 1), 0.45, 0.8),
            SignalKind.TurnStarted => (this.accent, 0.85, 1),
            _ => (default, 0, 0),
        };
        var share = Ease.Share(scene.Now, effect.Start, 0.6);
        if (ring.Strength <= 0 || share >= 1)
        {
            return;
        }

        var radius = this.unit * view.Token.Size * 0.4 * (1 + (ring.Reach * 1.4 * Ease.Out(share)));
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)(this.unit * 0.16 * (1 - share)), Color = ring.Tone.ToColor(ring.Strength * (1 - share)) };
        canvas.DrawCircle(this.CenterOf(view), (float)radius, paint);
    }

    private void DrawStrike(BoardEffect effect, TokenView target)
    {
        var time = scene.Now - effect.Start;
        if (scene.Find(effect.SourceId) is not { } source || source == target)
        {
            this.DrawSlash(effect, target, time, (0.8, 0.6));
            return;
        }

        var (x, y, gap) = TokenPose.Between(source, target);
        if (gap < Reach)
        {
            this.DrawSlash(effect, target, time, (x, y));
            return;
        }

        this.DrawShot(effect, (source, target), time, (x, y));
    }

    private void DrawShot(BoardEffect effect, (TokenView Source, TokenView Target) pair, double time, (double X, double Y) way)
    {
        var isMiss = effect.Kind == SignalKind.Miss;
        var flown = Ease.Share(time, 0.06, BoardTimeline.Contact - 0.06);
        var past = isMiss ? Ease.Share(time, BoardTimeline.Contact, 0.12) : 0;
        var tone = Tone.Mix(Tone.Of(pair.Source.Token.Color), Steel, 0.45);
        if (time > 0.06 && (flown < 1 || past is > 0 and < 1))
        {
            var side = isMiss ? 0.42 * pair.Target.Token.Size * flown : 0;
            for (var i = 0; i < 14; i++)
            {
                var share = Math.Max(0, flown + (past * 0.4) - (i * 0.02));
                var x = Ease.Lerp(pair.Source.CenterX, pair.Target.CenterX, share) - (way.Y * side);
                var y = Ease.Lerp(pair.Source.CenterY, pair.Target.CenterY, share) + (way.X * side);
                this.sprites.Add(Sprite.Glow, scene.CellToScreen(x, y), this.unit * (0.62 - (i * 0.035)), 0, tone.ToColor((1 - past) * (0.9 - (i * 0.06))), true);
                if (i == 0)
                {
                    this.sprites.Add(Sprite.Star, scene.CellToScreen(x, y), this.unit * 0.75, time * 9, Tone.White.ToColor(1 - past), true);
                }
            }
        }

        var hit = Ease.Share(time, BoardTimeline.Contact, 0.26);
        if (!isMiss && hit is > 0 and < 1)
        {
            var at = this.CenterOf(pair.Target);
            this.sprites.Add(Sprite.Glow, at, this.unit * pair.Target.Token.Size * (1 + hit), 0, tone.ToColor(0.9 * (1 - hit)), true);
            this.sprites.Add(Sprite.Star, at, this.unit * pair.Target.Token.Size * (1.1 + hit), 0.5, Tone.White.ToColor(1 - hit), true);
        }
    }

    private void DrawSlash(BoardEffect effect, TokenView target, double time, (double X, double Y) way)
    {
        var isMiss = effect.Kind == SignalKind.Miss;
        var share = Ease.Share(time, BoardTimeline.Contact - 0.07, 0.3);
        if (share is <= 0 or >= 1)
        {
            return;
        }

        var size = this.unit * target.Token.Size * 0.62;
        var head = Ease.Out(Ease.Share(share, 0, 0.45));
        var tail = Ease.Smooth(Ease.Share(share, 0.25, 0.75));
        var center = this.CenterOf(target);
        canvas.Save();
        canvas.Translate(center.X, center.Y);
        canvas.RotateRadians((float)(Math.Atan2(way.Y, way.X) + (isMiss ? 0.9 : 0.25)));
        if (isMiss)
        {
            canvas.Translate((float)(-size * 0.9), 0);
        }

        using var blade = Crescent(size, Ease.Lerp(-1.25, 1.25, tail), Ease.Lerp(-1.25, 1.25, head));
        using var paint = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Plus, Color = this.accent.ToColor(isMiss ? 0.2 : 0.55) };
        using (var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)(size * 0.12)))
        {
            paint.MaskFilter = blur;
            canvas.DrawPath(blade, paint);
            paint.MaskFilter = null;
        }

        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = Steel.ToColor(isMiss ? 0.4 : 1);
        canvas.DrawPath(blade, paint);
        canvas.Restore();
    }

    private void AddBurst(BoardEffect effect, TokenView view)
    {
        var time = scene.Now - effect.Start;
        var chance = new Chance(Chance.SeedOf(effect.TargetId ?? string.Empty) + effect.Amount);
        var size = view.Token.Size;
        var count = effect.Kind == SignalKind.Damage ? 28 : 18;
        for (var i = 0; i < count; i++)
        {
            var angle = (i + chance.Next()) / count * Math.Tau;
            var speed = chance.Between(0.5, 1);
            var life = chance.Between(0.45, 0.95);
            var share = time / life;
            if (share >= 1)
            {
                continue;
            }

            var way = Ease.Out(share) * speed * size;
            if (effect.Kind == SignalKind.Heal)
            {
                var rising = scene.CellToScreen(view.CenterX + (Math.Cos(angle) * 0.42 * size), view.CenterY + (0.35 * size) - (way * 0.95));
                this.sprites.Add(i % 3 == 0 ? Sprite.Star : Sprite.Glow, rising, this.unit * (i % 3 == 0 ? 0.34 : 0.2), 0, DamageTone.Heal.ToColor(1 - share), true);
            }
            else if (effect.Kind == SignalKind.Down)
            {
                var dust = scene.CellToScreen(view.CenterX + (Math.Cos(angle) * (0.3 + (way * 0.55))), view.CenterY + (Math.Sin(angle) * (0.3 + (way * 0.55))));
                this.sprites.Add(Sprite.Puff, dust, this.unit * size * (0.4 + (0.4 * share)), angle, Dust.ToColor(0.7 * (1 - share)), false);
            }
            else
            {
                var tone = DamageTone.Of(effect.Text);
                var spark = scene.CellToScreen(view.CenterX + (Math.Cos(angle) * (0.2 + (way * 1.05))), view.CenterY + (Math.Sin(angle) * (0.2 + (way * 1.05))) + (share * share * 0.35));
                this.sprites.Add(Sprite.Drop, spark, this.unit * chance.Between(0.2, 0.42) * (1 - (share * 0.7)), 0, tone.ToColor(Math.Min(1, 2 * (1 - share))), false);
                this.sprites.Add(Sprite.Glow, spark, this.unit * 0.42, 0, tone.ToColor(0.7 * (1 - share)), true);
            }
        }
    }

    private void DrawWords(BoardEffect effect, TokenView view)
    {
        var time = scene.Now - effect.Start;
        var (text, tone, share) = effect.Kind switch
        {
            SignalKind.Damage => (effect.Amount.ToString(CultureInfo.CurrentCulture), Tone.Mix(DamageTone.Of(effect.Text), Tone.White, 0.12), effect.ShareAt(scene.Now)),
            SignalKind.Heal => (string.Create(CultureInfo.CurrentCulture, $"+{effect.Amount}"), DamageTone.Heal, effect.ShareAt(scene.Now)),
            SignalKind.Miss => ("Miss", new Tone(0.86, 0.88, 0.92), Ease.Share(time, BoardTimeline.Contact, effect.Length - BoardTimeline.Contact)),
            SignalKind.Condition => (effect.Text, new Tone(0.86, 0.74, 1), effect.ShareAt(scene.Now)),
            _ => (string.Empty, default, 0),
        };
        if (text.Length == 0 || share <= 0)
        {
            return;
        }

        var isNumber = effect.Kind is SignalKind.Damage or SignalKind.Heal;
        var full = isNumber ? Math.Clamp(this.unit * 0.78, 24, 76) : Math.Clamp(this.unit * 0.32, 14, 26);
        var grown = Math.Max(0.05, Ease.Overshoot(Ease.Share(share, 0, 0.16)));
        using var font = Fonts.For(text, isNumber ? "Cambria" : Fonts.Reading, full, true);
        var from = scene.CellToScreen(view.CenterX, view.CenterY - (view.Token.Size * 0.32));
        var rise = (Ease.Out(share) * this.unit * 0.62) + (full * 0.2);
        var fade = 1 - Ease.Smooth(Ease.Share(share, 0.68, 0.32));
        canvas.Save();
        canvas.Translate(from.X, (float)(from.Y - rise));
        canvas.Scale((float)grown);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, StrokeWidth = (float)(full * 0.2), Color = SKColors.Black.WithAlpha((byte)(215 * fade)) };
        canvas.DrawText(text, 0, 0, SKTextAlign.Center, font, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = tone.ToColor(fade);
        canvas.DrawText(text, 0, 0, SKTextAlign.Center, font, paint);
        canvas.Restore();
    }
}
