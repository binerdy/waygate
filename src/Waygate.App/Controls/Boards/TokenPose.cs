using Waygate.App.Controls.Shaping;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal readonly record struct TokenPose(double X, double Y, double Scale, double Flash)
{
    public static TokenPose Of(BoardScene scene, TokenView view)
    {
        var id = view.Token.Id;
        var pose = new TokenPose(0, 0, 1, 0);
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

    private TokenPose Hop(double steps)
    {
        var lift = Math.Abs(Math.Sin(Math.PI * steps));
        return this with { Y = this.Y - (0.09 * lift), Scale = this.Scale + (0.05 * lift) };
    }
}
