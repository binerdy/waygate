using Waygate.App.Controls.Shaping;
using Waygate.Core.Battles;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal readonly record struct TokenPose(double X, double Y, double Scale, double Flash)
{
    public static TokenPose Of(BoardScene scene, TokenView view)
    {
        var id = view.Token.Id;
        var pose = new TokenPose(view.Token.Conditions.Contains("frightened") ? 0.018 * Math.Sin(scene.Now * 34) : 0, 0, 1, 0);
        foreach (var effect in scene.Timeline.Effects.Where(e => e.IsActive(scene.Now)))
        {
            var time = scene.Now - effect.Start;
            pose = effect.Kind switch
            {
                SignalKind.Strike or SignalKind.Miss when effect.SourceId == id && scene.Find(effect.TargetId) is { } target && target != view => pose.Lunge(view, target, time),
                SignalKind.Strike when effect.TargetId == id => pose.Shake(time - BoardTimeline.Contact, 0.09),
                SignalKind.Miss when effect.TargetId == id && scene.Find(effect.SourceId) is { } source => pose.Dodge(source, view, time),
                SignalKind.Damage when effect.TargetId == id => pose.Shake(time, 0.12),
                SignalKind.Heal when effect.TargetId == id => pose with { Scale = pose.Scale + (0.1 * Ease.Bump(time, 0, 0.45)) },
                SignalKind.Move when effect.SourceId == id => pose.Hop(effect.ShareAt(scene.Now) * (effect.Path.Count - 1)),
                SignalKind.TurnStarted when effect.SourceId == id => pose with { Scale = pose.Scale + (0.14 * Ease.Bump(time, 0, 0.4)) },
                SignalKind.Cast when effect.SourceId == id => pose with { Y = pose.Y - (0.1 * Ease.Bump(time, 0, 0.7)), Scale = pose.Scale + (0.08 * Ease.Bump(time, 0, 0.7)) },
                SignalKind.Reaction or SignalKind.Saved or SignalKind.Stable when effect.TargetId == id => pose with { Scale = pose.Scale + (0.1 * Ease.Bump(time, 0, 0.35)) },
                SignalKind.NotSaved or SignalKind.DeathSaveFailed or SignalKind.FocusLost when effect.TargetId == id => pose.Shake(time, 0.06),
                SignalKind.Death when effect.TargetId == id => pose.Shake(time, 0.16),
                SignalKind.Revived when effect.TargetId == id => pose with { Y = pose.Y - (0.22 * Ease.Bump(time, 0, 0.55)), Scale = pose.Scale + (0.15 * Ease.Bump(time, 0, 0.55)) },
                SignalKind.Maneuver when effect.SourceId == id => pose.Maneuver(effect.Style, time),
                _ => pose,
            };
        }

        return pose;
    }

    // From the first to the second token, one cell long, and the distance between their rims.
    public static (double X, double Y, double Gap) Between(TokenView from, TokenView to)
    {
        var x = to.CenterX - from.CenterX;
        var y = to.CenterY - from.CenterY;
        var length = Math.Max(0.001, Math.Sqrt((x * x) + (y * y)));
        return (x / length, y / length, length - ((from.Token.Size + to.Token.Size) / 2.0));
    }

    private TokenPose Lunge(TokenView view, TokenView target, double time)
    {
        var (x, y, gap) = Between(view, target);
        var back = -0.14 * Ease.Bump(time, 0, 0.18);
        var reach = time < BoardTimeline.Contact ? Ease.In(Ease.Share(time, 0.1, 0.16)) : 1 - Ease.Smooth(Ease.Share(time, BoardTimeline.Contact, 0.26));
        var forth = gap < 0.75 ? 0.42 * reach : 0;
        return this with { X = this.X + (x * (back + forth)), Y = this.Y + (y * (back + forth)) };
    }

    private TokenPose Dodge(TokenView source, TokenView view, double time)
    {
        var (x, y, _) = Between(source, view);
        var way = 0.3 * Ease.Bump(time, BoardTimeline.Contact - 0.1, 0.36);
        return this with { X = this.X - (y * way) + (x * way * 0.4), Y = this.Y + (x * way) + (y * way * 0.4) };
    }

    private TokenPose Shake(double time, double reach)
    {
        if (time is < 0 or > 0.32)
        {
            return this;
        }

        var rest = 1 - (time / 0.32);
        return this with { X = this.X + (reach * rest * Math.Sin(time * 62)), Y = this.Y + (reach * 0.5 * rest * Math.Sin((time * 47) + 1)), Flash = Math.Max(this.Flash, rest) };
    }

    private TokenPose Maneuver(string id, double time) => id switch
    {
        BasicActions.Dash => this with { X = this.X + (0.16 * Math.Sin(time * 26) * (1 - Ease.Share(time, 0, 0.5))) },
        BasicActions.Dodge => this with { X = this.X + (0.24 * Math.Sin(Ease.Share(time, 0, 0.6) * Math.Tau)) },
        BasicActions.Disengage => this with { Y = this.Y + (0.2 * Ease.Bump(time, 0, 0.45)) },
        BasicActions.Hide => this with { Scale = this.Scale - (0.22 * Ease.Bump(time, 0, 0.9)) },
        BasicActions.StandUp => this with { Y = this.Y - (0.2 * Ease.Bump(time, 0, 0.45)) },
        _ => this with { Scale = this.Scale + (0.1 * Ease.Bump(time, 0, 0.4)) },
    };

    private TokenPose Hop(double steps)
    {
        var lift = Math.Abs(Math.Sin(Math.PI * steps));
        return this with { Y = this.Y - (0.09 * lift), Scale = this.Scale + (0.05 * lift) };
    }
}
