using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal readonly record struct Particle(ParticleKind Kind, double Birth, double Life, Vec Origin, Vec Velocity, double Fall, double Drag, double Size, double Twist, Tone Tone)
{
    // Closed form, so any moment of the scene can be drawn without playing the ones before it.
    public Vec At(double age)
    {
        var travel = this.Drag > 0 ? (1 - Math.Exp(-this.Drag * age)) / this.Drag : age;
        var point = this.Origin + (this.Velocity * travel) - (Vec.AxisZ * (this.Fall * age * age / 2));
        var bounce = this.Kind is ParticleKind.Coin or ParticleKind.Spark or ParticleKind.Chip ? Math.Min(1, -point.Z * 0.35) * Math.Exp(-age * 2) : 0;
        return point.Z >= 0 ? point : point with { Z = bounce };
    }
}
