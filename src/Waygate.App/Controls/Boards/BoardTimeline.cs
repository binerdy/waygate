using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed class BoardTimeline
{
    public const double Contact = 0.26;

    private const double SecondsPerCell = 0.1;
    private const double LongestWalk = 1.3;

    public List<BoardEffect> Effects { get; } = [];

    public bool IsBusy => this.Effects.Count > 0;

    public void Add(TableSignal signal, double now)
    {
        if (signal.Kind == SignalKind.Throw || (signal.Kind == SignalKind.Move && signal.Path.Count == 0))
        {
            return;
        }

        // What covers a whole area needs no separate blow for everybody inside it.
        if (signal.Kind == SignalKind.Strike && this.Effects.Exists(e => e.Kind == SignalKind.Area && e.SourceId == signal.SourceId))
        {
            return;
        }

        var length = signal.Kind switch
        {
            SignalKind.Move => 0.1 + Math.Min(LongestWalk, SecondsPerCell * Math.Max(1, signal.Path.Count - 1)),
            SignalKind.Strike when signal.IsCritical => 1.3,
            SignalKind.Strike or SignalKind.Miss => 0.62,
            SignalKind.Damage or SignalKind.Heal => 1.15,
            SignalKind.Down => 0.9,
            SignalKind.TurnStarted => 0.8,
            SignalKind.Cast or SignalKind.Area => 1.15,
            SignalKind.Death or SignalKind.Revived => 1.9,
            _ => 1.3,
        };
        this.Effects.Add(new BoardEffect(signal.Kind, this.StartOf(signal, now), length, signal.SourceId, signal.TargetId ?? signal.SourceId, signal.Text)
        {
            Path = signal.Path,
            Amount = signal.Amount,
            Style = signal.Kind == SignalKind.Damage ? signal.Text : signal.Style,
            IsSpell = signal.IsSpell,
            IsCritical = signal.IsCritical,
        });
    }

    public void Clean(double now) => this.Effects.RemoveAll(e => e.End <= now);

    public BoardEffect? MoveOf(string tokenId) => this.Effects.Find(e => e.Kind == SignalKind.Move && e.SourceId == tokenId);

    private double StartOf(TableSignal signal, double now)
    {
        var target = signal.TargetId ?? signal.SourceId;
        var strikes = this.Effects.Where(e => e.Kind is SignalKind.Strike or SignalKind.Miss);
        var walks = this.Effects.Where(e => e.Kind == SignalKind.Move && (e.SourceId == signal.SourceId || e.SourceId == target)).Select(e => e.End);
        var areas = this.Effects.Where(e => e.Kind == SignalKind.Area && e.SourceId == signal.SourceId).Select(e => e.Start + 0.35);
        var casts = this.Effects.Where(e => e.Kind == SignalKind.Cast && e.SourceId == signal.SourceId).Select(e => e.Start + 0.4);
        var contacts = strikes.Where(e => e.TargetId == target).Select(e => e.Start + Contact);
        var before = this.Effects.Where(e => e.TargetId == target && e.Kind is not (SignalKind.Move or SignalKind.Strike or SignalKind.Miss or SignalKind.TurnStarted)).Select(e => e.Start + (e.Kind == signal.Kind ? 0.22 : 0.3));
        var waits = signal.Kind switch
        {
            SignalKind.Strike or SignalKind.Miss => walks.Concat(casts).Concat(strikes.Select(e => e.Start + (e.TargetId == target ? 0.5 : 0.14))),
            SignalKind.Area => casts,
            SignalKind.Damage or SignalKind.Heal => contacts.Concat(this.Effects.Where(e => e.Kind is SignalKind.Area).Select(e => e.Start + 0.35))
                .Concat(this.Effects.Where(e => e.Kind == signal.Kind && e.TargetId == target).Select(e => e.Start + 0.22)),
            SignalKind.TurnStarted or SignalKind.Move => walks,
            _ => contacts.Concat(areas).Concat(before),
        };
        return waits.Append(now).Max();
    }
}
