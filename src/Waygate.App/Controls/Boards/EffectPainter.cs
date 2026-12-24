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
    private readonly EffectStyle style = EffectStyle.Of(palette);
    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly float unit = (float)(scene.Grid.CellSize * scene.View.Scale);

    public void DrawBelow()
    {
        var sigils = new SigilPainter(canvas, this.sprites, this.style);
        var areas = new AreaPainter(canvas, this.sprites, scene, this.style);
        foreach (var effect in scene.Timeline.Effects.Where(e => e.IsActive(scene.Now)))
        {
            if (effect.Kind == SignalKind.Move)
            {
                this.DrawTrail(effect);
            }
            else if (effect.Kind == SignalKind.Area)
            {
                areas.DrawGround(effect);
            }
            else if (scene.Find(effect.TargetId) is { } view)
            {
                var look = EffectLook.Of(effect);
                if (effect.Kind == SignalKind.Cast)
                {
                    sigils.Draw(this.CenterOf(view), this.unit * view.Token.Size * 0.4, look.Tone, effect.ShareAt(scene.Now), scene.Now);
                }

                this.DrawRing(effect, look, view);
            }
        }

        this.sprites.Draw(canvas);
    }

    public void DrawAbove()
    {
        var active = scene.Timeline.Effects.Where(e => e.IsActive(scene.Now)).ToList();
        var areas = new AreaPainter(canvas, this.sprites, scene, this.style);
        foreach (var effect in active)
        {
            if (effect.Kind == SignalKind.Area)
            {
                areas.DrawAbove(effect);
            }
            else if (scene.Find(effect.TargetId) is { } target)
            {
                if (effect.Kind is SignalKind.Strike or SignalKind.Miss)
                {
                    this.DrawStrike(effect, target);
                }

                this.AddBurst(effect, EffectLook.Of(effect), target);
            }
        }

        this.sprites.Draw(canvas);
        this.DrawWords(active);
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

    private static SKPath Thrust(double size, double tail, double head)
    {
        var from = (float)(Ease.Lerp(-1.7, 0.7, tail) * size);
        var tip = (float)(Ease.Lerp(-1.7, 0.9, head) * size);
        var half = (float)(size * 0.13);
        using var builder = new SKPathBuilder();
        builder.AddPoly([new SKPoint(from, 0), new SKPoint(tip - (half * 3), -half), new SKPoint(tip, 0), new SKPoint(tip - (half * 3), half)]);
        return builder.Detach();
    }

    private static SKPath Crash(double size, double head)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. Enumerable.Range(0, 18).Select(i => (Angle: i * Math.Tau / 18, Reach: size * head * (i % 2 == 0 ? 1.15 + (0.25 * Math.Sin(i * 5)) : 0.45))).Select(p => new SKPoint((float)(Math.Cos(p.Angle) * p.Reach), (float)(Math.Sin(p.Angle) * p.Reach)))]);
        return builder.Detach();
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

    private void DrawRing(BoardEffect effect, EffectLook look, TokenView view)
    {
        var share = Ease.Share(scene.Now, effect.Start + look.Delay, 0.6);
        if (look.Ring > 0 && share is > 0 and < 1)
        {
            var radius = this.unit * view.Token.Size * 0.4 * (1 + (0.9 * Ease.Out(share)));
            RingPainter.Draw(canvas, this.CenterOf(view), radius, this.unit * 0.16 * (1 - share), effect.Kind == SignalKind.TurnStarted ? this.accent : look.Tone, look.Ring * (1 - share), this.style.Ring, scene.Now);
        }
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
        var paleness = effect.IsSpell ? 0.1 : 0.4;
        var tone = effect.IsSpell || effect.Style.Length > 0 ? Tone.Mix(DamageTone.Of(effect.Style), Tone.White, paleness) : Tone.Mix(Tone.Of(pair.Source.Token.Color), Steel, 0.45);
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
                    this.AddHead(effect, scene.CellToScreen(x, y), Math.Atan2(way.Y, way.X), time, 1 - past);
                }
                else if (i % 4 == 0)
                {
                    this.sprites.Add(effect.IsSpell ? this.style.Ornament : Sprite.Puff, scene.CellToScreen(x, y), this.unit * 0.3, i, Tone.Mix(tone, this.style.Tint, 0.5).ToColor(0.6 * (1 - past)), false);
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

    private void AddHead(BoardEffect effect, SKPoint at, double angle, double time, double strength)
    {
        if (effect.IsSpell)
        {
            var sprite = EffectLook.SpriteOf(effect.Style);
            this.sprites.Add(sprite == Sprite.Drop ? Sprite.Star : sprite, at, this.unit * 0.8, sprite is Sprite.Shard or Sprite.Bolt ? angle + (Math.PI / 2) : time * 9, Tone.White.ToColor(strength), true);
            return;
        }

        switch (this.style.Ring)
        {
            case RingShape.Wave:
                this.sprites.Add(Sprite.Drop, at, this.unit * 0.45, 0, new Tone(0.2, 0.2, 0.22).ToColor(strength), false);
                break;
            case RingShape.Sigil:
                this.sprites.Add(Sprite.Star, at, this.unit * 0.75, time * 9, Tone.White.ToColor(strength), true);
                break;
            default:
                this.sprites.Add(Sprite.Shard, at, this.unit * 0.6, angle + (Math.PI / 2), new Tone(0.9, 0.86, 0.78).ToColor(strength), false);
                break;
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

        var kind = effect.Style.ToUpperInvariant();
        using var blade = kind switch
        {
            "PIERCING" => Thrust(size, tail, head),
            "BLUDGEONING" => Crash(size, head),
            _ => Crescent(size, Ease.Lerp(-1.25, 1.25, tail), Ease.Lerp(-1.25, 1.25, head)),
        };
        using var paint = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Plus, Color = (effect.IsSpell ? DamageTone.Of(effect.Style) : this.accent).ToColor(isMiss ? 0.2 : 0.55) };
        using (var blur = Blur.Of(size * 0.12))
        {
            paint.ImageFilter = blur;
            canvas.DrawPath(blade, paint);
            paint.ImageFilter = null;
        }

        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = Steel.ToColor(isMiss ? 0.4 : 1);
        canvas.DrawPath(blade, paint);
        canvas.Restore();
    }

    private void AddBurst(BoardEffect effect, EffectLook look, TokenView view)
    {
        var time = scene.Now - effect.Start - look.Delay;
        if (look.Pattern == BurstPattern.None || time <= 0)
        {
            return;
        }

        var chance = new Chance(Chance.SeedOf(effect.TargetId ?? string.Empty) + effect.Amount);
        var length = Math.Min(1.4, effect.Length - look.Delay);
        for (var i = 0; i < look.Count; i++)
        {
            var angle = (i + chance.Next()) / look.Count * Math.Tau;
            var pace = chance.Between(0.5, 1);
            var share = time / (length * chance.Between(0.5, 0.95));
            var grain = chance.Between(0.7, 1.25);
            if (share >= 1)
            {
                continue;
            }

            var (x, y) = BurstPath.At(look.Pattern, this.style, angle, pace, share);
            var isOrnament = look.Pattern != BurstPattern.Dust && i % 4 == 3;
            var sprite = look.Sprite == Sprite.Drop ? this.style.Spark : look.Sprite;
            this.AddGrain(isOrnament ? this.style.Ornament : sprite, scene.CellToScreen(view.CenterX + (x * view.Token.Size), view.CenterY + (y * view.Token.Size)), (look, isOrnament, angle, share, grain * Math.Sqrt(view.Token.Size)));
        }
    }

    private void AddGrain(Sprite sprite, SKPoint at, (EffectLook Look, bool IsOrnament, double Angle, double Share, double Size) grain)
    {
        var fade = Math.Min(1, 2 * (1 - grain.Share));
        var tone = grain.IsOrnament ? Tone.Mix(grain.Look.Tone, this.style.Tint, 0.55) : grain.Look.Tone;
        if (sprite == Sprite.Puff)
        {
            this.sprites.Add(sprite, at, this.unit * grain.Size * (0.4 + (0.45 * grain.Share)), grain.Angle, tone.ToColor(0.7 * (1 - grain.Share)), false);
            return;
        }

        var isTurned = sprite is Sprite.Shard or Sprite.Bolt;
        this.sprites.Add(sprite, at, this.unit * (sprite == Sprite.Drop ? 0.3 : 0.44) * grain.Size * (1 - (0.6 * grain.Share)), isTurned ? grain.Angle + (Math.PI / 2) : 0, tone.ToColor(fade), sprite is Sprite.Star or Sprite.Glow);
        this.sprites.Add(Sprite.Glow, at, this.unit * 0.42 * grain.Size, 0, tone.ToColor(0.55 * (1 - grain.Share)), true);
    }

    private void DrawWords(List<BoardEffect> active)
    {
        var painter = new WordPainter(canvas, this.sprites, this.style, palette.DisplayFont);
        var lanes = active.Where(e => e.Kind is SignalKind.Damage or SignalKind.Heal && e.TargetId is not null).Select(e => e.TargetId!).Distinct().ToDictionary(id => id, _ => 1);
        foreach (var effect in active)
        {
            var look = EffectLook.Of(effect);
            var share = Ease.Share(scene.Now, effect.Start + look.Delay, effect.Length - look.Delay);
            if (look.Word.Length == 0 || share <= 0 || scene.Find(effect.TargetId) is not { } view)
            {
                continue;
            }

            var size = WordPainter.SizeOf(look.IsNumber, this.unit);
            var lane = look.IsNumber ? 0 : lanes.GetValueOrDefault(view.Token.Id);
            lanes[view.Token.Id] = Math.Max(1, look.IsNumber ? lanes.GetValueOrDefault(view.Token.Id) : lane + 1);
            var from = scene.CellToScreen(view.CenterX, view.CenterY - (view.Token.Size * 0.32));
            var rise = (Ease.Out(share) * this.unit * 0.62) + (size * 0.2) - (lane * size * 1.15);
            painter.Draw(look.Word, new SKPoint(from.X, (float)(from.Y - rise)), size, Tone.Mix(look.Tone, Tone.White, look.Tone.Brightness < 0.6 ? 0.45 : 0.18), share, look.IsStruckOut);
        }
    }
}
