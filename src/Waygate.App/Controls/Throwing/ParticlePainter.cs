using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class ParticlePainter(SKCanvas canvas, Lens lens, StageLight light)
{
    private static readonly Tone FlameHeart = new(1, 0.93, 0.62);
    private static readonly Tone FlameEnd = new(0.75, 0.12, 0.04);

    private readonly SpriteBatch sprites = new();

    // Ripples lie on the table and belong under the dice.
    public void DrawGround(List<Particle> particles, double time, double opacity)
    {
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, BlendMode = SKBlendMode.Plus };
        foreach (var p in particles.Where(p => p.Kind == ParticleKind.Ripple && time > p.Birth && time < p.Birth + p.Life))
        {
            var share = (time - p.Birth) / p.Life;
            canvas.Save();
            canvas.Concat(lens.Plane(p.Origin, Vec.AxisX, Vec.AxisY));
            paint.StrokeWidth = (float)(0.16 * (1 - share));
            paint.Color = p.Tone.ToColor(opacity * 0.75 * (1 - share) * (1 - share));
            canvas.DrawCircle(0, 0, (float)(0.6 + (p.Size * Ease.Out(share))), paint);
            canvas.Restore();
        }
    }

    public void Draw(List<Particle> particles, double time, double opacity)
    {
        foreach (var particle in particles)
        {
            var age = time - particle.Birth;
            if (age > 0 && age < particle.Life && particle.Kind != ParticleKind.Ripple)
            {
                this.DrawOne(particle, age, age / particle.Life, opacity);
            }
        }

        this.sprites.Draw(canvas);
    }

    private void DrawOne(Particle p, double age, double share, double opacity)
    {
        var at = p.At(age);
        var spot = lens.Project(at);
        var unit = lens.PixelsPerUnit(at);
        var size = p.Size * unit;
        var fade = opacity * (1 - (share * share));
        switch (p.Kind)
        {
            case ParticleKind.Spark:
                this.DrawStreak(p, age, spot, size, fade);
                break;
            case ParticleKind.Coin:
                this.DrawCoin(p, age, spot, size, fade);
                break;
            case ParticleKind.Droplet:
                this.sprites.Add(Sprite.Drop, spot, size * 2.4, 0, p.Tone.ToColor(fade), false);
                break;
            case ParticleKind.Chip:
                this.sprites.Add(Sprite.Drop, spot, size * 2.2, p.Twist * age, (p.Tone * 0.8).ToColor(fade), false);
                break;
            case ParticleKind.Dust:
                this.sprites.Add(Sprite.Puff, spot, size * (1 + (share * 2.2)), p.Twist * 0.2 * age, (p.Tone * light.KeyTone).ToColor(0.42 * fade * (1 - share)), false);
                break;
            case ParticleKind.Smoke:
                this.sprites.Add(Sprite.Puff, spot, size * (0.9 + (share * 2.1)), (p.Twist * 0.15 * age) + p.Twist, p.Tone.ToColor(0.6 * fade * (1 - share) * Ease.Share(share, 0, 0.12)), false);
                break;
            case ParticleKind.Star:
                var twinkle = 0.55 + (0.45 * Math.Sin((age * 22) + p.Twist));
                this.sprites.Add(Sprite.Star, spot, size * 1.7 * (0.5 + twinkle), p.Twist * 0.15, p.Tone.ToColor(0.8 * fade * twinkle), true);
                break;
            case ParticleKind.Flame:
                var heat = share < 0.4 ? Tone.Mix(FlameHeart, p.Tone, share / 0.4) : Tone.Mix(p.Tone, FlameEnd, (share - 0.4) / 0.6);
                this.sprites.Add(Sprite.Puff, spot, size * (1.5 - share), p.Twist + (p.Twist * 0.4 * age), heat.ToColor(0.4 * fade * (1 - share)), true);
                break;
            default:
                this.sprites.Add(Sprite.Glow, spot, size * 3.4, 0, p.Tone.ToColor(fade), true);
                this.sprites.Add(Sprite.Glow, spot, size * 1.2, 0, Tone.White.ToColor(fade * 0.9), true);
                break;
        }
    }

    private void DrawStreak(Particle p, double age, SKPoint spot, double size, double fade)
    {
        var tail = lens.Project(p.At(Math.Max(0, age - 0.035)));
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeWidth = (float)Math.Max(1.1, size * 0.55), BlendMode = SKBlendMode.Plus, Color = Tone.Mix(p.Tone, Tone.White, 0.35).ToColor(fade) };
        canvas.DrawLine(tail, spot, paint);
        this.sprites.Add(Sprite.Glow, spot, size * 6, 0, p.Tone.ToColor(fade * 0.45), true);
    }

    private void DrawCoin(Particle p, double age, SKPoint spot, double size, double fade)
    {
        var turn = Math.Cos((age * 13) + p.Twist);
        var width = (float)(size * Math.Max(0.12, Math.Abs(turn)));
        var height = (float)size;
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Save();
        canvas.RotateDegrees((float)(p.Twist * 25), spot.X, spot.Y);
        paint.Color = (p.Tone * 0.5).ToColor(fade);
        canvas.DrawOval(spot.X + (height * 0.12f), spot.Y, width, height, paint);
        paint.Color = Tone.Mix(p.Tone * 0.8, Tone.White, Math.Pow(Math.Abs(turn), 8) * 0.55).ToColor(fade);
        canvas.DrawOval(spot.X, spot.Y, width, height, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = height * 0.12f;
        paint.Color = (p.Tone * 0.62).ToColor(fade);
        canvas.DrawOval(spot.X, spot.Y, width * 0.68f, height * 0.68f, paint);
        canvas.Restore();
    }
}
