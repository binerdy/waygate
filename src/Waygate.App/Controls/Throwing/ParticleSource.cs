using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal sealed class ParticleSource(Chance chance, double density)
{
    private static readonly Tone Gold = new(1, 0.82, 0.32);
    private static readonly Tone Foam = new(0.82, 0.97, 1);

    public List<Particle> All { get; } = [];

    public void Strike(DieMaterial material, Impact impact)
    {
        var force = Math.Min(1.4, impact.Strength / 11);
        var at = impact.Position;
        switch (material.Skin.Effect)
        {
            case DiceEffect.Dust:
                this.Repeat(9 * force, () => this.Burst(ParticleKind.Dust, impact.Time, at, 3.2 * force, 0.8, 0.8, Tone.Mix(material.Dark, material.Body, chance.Next())));
                this.Repeat(9 * force, () => this.Burst(ParticleKind.Chip, impact.Time, at, 6 * force, 3.2, 0.07, material.Body));
                break;
            case DiceEffect.Coins:
                this.Repeat(4.5 * force, () => this.Burst(ParticleKind.Coin, impact.Time, at, 5.5 * force, 9, 0.3, Gold));
                this.Repeat(9 * force, () => this.Burst(ParticleKind.Star, impact.Time, at, 5 * force, 3, 0.4, Gold));
                break;
            case DiceEffect.Splash:
                this.Ring(impact, 0.9, 1.4 + (1.6 * force), Tone.Mix(material.Edge, Foam, 0.4));
                this.Repeat(28 * force, () => this.Burst(ParticleKind.Droplet, impact.Time, at, 4.4 * force, 7.5, 0.13, Tone.Mix(material.Edge, Foam, chance.Next())));
                break;
            case DiceEffect.Smoke:
                this.Repeat(9 * force, () => this.Burst(ParticleKind.Smoke, impact.Time, at, 2.8 * force, 1.6, 1.2, new Tone(0.36, 0.35, 0.36)));
                this.Repeat(14 * force, () => this.Burst(ParticleKind.Spark, impact.Time, at, 8 * force, 5, 0.09, new Tone(1, 0.55, 0.2)));
                break;
            case DiceEffect.Stars:
                this.Ring(impact, 0.7, 1.3 + (1.4 * force), material.Edge);
                this.Repeat(13 * force, () => this.Burst(ParticleKind.Star, impact.Time, at, 6 * force, 4.2, 0.42, Tone.Mix(material.Edge, chance.Next() < 0.3 ? Gold : Tone.White, chance.Next() * 0.7)));
                this.Repeat(12 * force, () => this.Burst(ParticleKind.Ember, impact.Time, at, 3 * force, 3, 0.26, material.Edge));
                break;
            case DiceEffect.Flames:
                this.Repeat(20 * force, () => this.Burst(ParticleKind.Flame, impact.Time, at, 3.4 * force, 3.4, 1.15, material.Edge));
                this.Repeat(10 * force, () => this.Burst(ParticleKind.Ember, impact.Time, at, 5 * force, 5, 0.2, material.Edge));
                break;
            default:
                this.Repeat(26 * force, () => this.Burst(ParticleKind.Spark, impact.Time, at, 8.5 * force, 6, 0.08, Tone.Mix(material.Edge, Tone.White, chance.Next() * 0.4)));
                this.Repeat(6 * force, () => this.Burst(ParticleKind.Ember, impact.Time, at, 2.6, 3, 0.2, material.Edge));
                break;
        }
    }

    public void Trail(DieMaterial material, Track track, double from)
    {
        var step = 1 / (55 * density);
        for (var time = from; time < track.RestAt; time += step)
        {
            var here = track.At(time);
            var speed = (track.At(time + 0.01).Position - here.Position) * 100;
            if (speed.Length < 5)
            {
                continue;
            }

            var origin = here.Position + (chance.Direction() * 0.6);
            var drift = (speed * 0.12) + (chance.Direction() * 0.8);
            var (kind, size, life, fall) = Wake(material.Skin.Effect);
            this.All.Add(new Particle(kind, time, life * chance.Between(0.6, 1.2), origin, drift, fall, 1.5, size * chance.Between(0.5, 1.2), chance.Between(-4, 4), kind == ParticleKind.Smoke ? new Tone(0.3, 0.29, 0.3) : Tone.Mix(material.Edge, Tone.White, chance.Next() * 0.3)));
        }
    }

    public void Celebrate(DieMaterial material, Vec at, double time)
    {
        this.Repeat(80, () => this.Burst(ParticleKind.Spark, time, at, 13, 11, 0.1, Tone.Mix(Gold, Tone.White, chance.Next() * 0.5)));
        this.Repeat(44, () => this.Burst(ParticleKind.Star, time + (chance.Next() * 0.35), at, 9, 9, 0.8, Tone.Mix(Gold, material.Edge, chance.Next())));
        for (var wave = 0; wave < 3; wave++)
        {
            this.Strike(material, new Impact(time + (wave * 0.16), 0, at, 17));
        }
    }

    public void Mourn(Vec at, double time)
    {
        this.Repeat(26, () => this.Burst(ParticleKind.Smoke, time + (chance.Next() * 0.5), at, 3.4, 2.2, 1.9, new Tone(0.2, 0.12, 0.13)));
        this.Repeat(20, () => this.Burst(ParticleKind.Chip, time, at, 8, 6, 0.1, new Tone(0.4, 0.3, 0.28)));
        this.Repeat(16, () => this.Burst(ParticleKind.Ember, time + (chance.Next() * 0.4), at, 2.4, 3, 0.22, new Tone(1, 0.22, 0.14)));
    }

    public void Add(Particle particle) => this.All.Add(particle);

    private static (ParticleKind Kind, double Size, double Life, double Fall) Wake(DiceEffect effect) => effect switch
    {
        DiceEffect.Dust => (ParticleKind.Dust, 0.7, 0.5, 0),
        DiceEffect.Coins => (ParticleKind.Star, 0.35, 0.5, 3),
        DiceEffect.Splash => (ParticleKind.Droplet, 0.17, 0.5, 12),
        DiceEffect.Smoke => (ParticleKind.Smoke, 1.0, 0.75, -1.5),
        DiceEffect.Stars => (ParticleKind.Star, 0.4, 0.8, 1.2),
        DiceEffect.Flames => (ParticleKind.Flame, 1.0, 0.5, -5),
        _ => (ParticleKind.Ember, 0.24, 0.6, 2),
    };

    private static (double Life, double Fall, double Drag) Nature(ParticleKind kind) => kind switch
    {
        ParticleKind.Spark => (0.55, 26, 1.5),
        ParticleKind.Ember => (1.1, -1.5, 2.4),
        ParticleKind.Dust => (0.9, -0.4, 4),
        ParticleKind.Chip => (0.6, 26, 1),
        ParticleKind.Coin => (1.0, 26, 0.4),
        ParticleKind.Droplet => (0.6, 24, 0.6),
        ParticleKind.Smoke => (1.3, -1.6, 2.6),
        ParticleKind.Star => (0.95, 3, 2.8),
        ParticleKind.Flame => (0.55, -9, 3),
        _ => (0.8, 0, 0),
    };

    // Only firm hits of a few dice leave a ring; many rings at once are just noise.
    private void Ring(Impact impact, double life, double reach, Tone tone)
    {
        if (impact.Strength > 4 / density)
        {
            this.All.Add(new Particle(ParticleKind.Ripple, impact.Time, life, impact.Position, Vec.Zero, 0, 0, reach, 0, tone));
        }
    }

    private void Repeat(double count, Action action)
    {
        var rounds = (int)Math.Round(count * density);
        for (var i = 0; i < rounds; i++)
        {
            action();
        }
    }

    private void Burst(ParticleKind kind, double time, Vec at, double reach, double climb, double size, Tone tone)
    {
        var direction = chance.Direction() with { Z = 0 };
        var velocity = (direction * (reach * chance.Between(0.35, 1.1))) + (Vec.AxisZ * (climb * chance.Between(0.25, 1.05)));
        var (life, fall, drag) = Nature(kind);
        this.All.Add(new Particle(kind, time, life * chance.Between(0.55, 1.15), at + (direction * 0.5) + new Vec(0, 0, 0.1), velocity, fall, drag, size * chance.Between(0.6, 1.3), chance.Between(-7, 7), tone));
    }
}
