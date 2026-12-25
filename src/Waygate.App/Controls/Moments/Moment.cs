using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Moments;

internal sealed record Moment(MomentKind Kind, double Start, string Title, string Subtitle, Tone Tone)
{
    public bool IsGlow => this.Kind is MomentKind.Hurt or MomentKind.Healed or MomentKind.Dying or MomentKind.Death;

    public double Length => this.Kind switch
    {
        MomentKind.Round => 1.3,
        MomentKind.Turn => 2,
        MomentKind.Hurt or MomentKind.Healed => 0.9,
        MomentKind.Dying => 1.6,
        MomentKind.Death => 2.4,
        MomentKind.LevelUp or MomentKind.LongRest => 3.4,
        _ => 2.6,
    };
}
