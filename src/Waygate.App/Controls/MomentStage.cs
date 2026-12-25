using SkiaSharp;
using Waygate.App.Controls.Boards;
using Waygate.App.Controls.Moments;
using Waygate.App.Controls.Painting;
using Waygate.App.Theming;
using Waygate.Core.Table;

namespace Waygate.App.Controls;

public sealed partial class MomentStage : AnimatedCanvas
{
    private static readonly Tone Gold = new(1, 0.82, 0.38);
    private static readonly Tone Blood = new(0.85, 0.1, 0.1);
    private static readonly Tone Night = new(0.62, 0.72, 1);
    private static readonly Tone Hearth = new(1, 0.62, 0.28);

    private readonly List<Moment> running = [];

    public MomentStage() => this.IsHitTestVisible = false;

    // Own means that it happens to a character of whoever sits in front of this screen.
    public void Play(TableSignal signal, bool isOwn, string? hero)
    {
        ArgumentNullException.ThrowIfNull(signal);
        this.Show(this.MomentOf(signal, isOwn, hero));
    }

    public void ClearField() => this.Show(this.Create(MomentKind.Over, Tr("The field is yours"), Tr("No enemy in sight is left standing."), Gold));

    protected override void Advance()
    {
        this.running.RemoveAll(m => this.Seconds - m.Start > m.Length);
        this.Pace = this.running.Count > 0 ? Pace.Smooth : Pace.Still;
    }

    protected override void Paint(SKCanvas canvas, SKSize size)
    {
        var painter = new MomentPainter(canvas, size, ThemeService.Current);
        foreach (var moment in this.running)
        {
            painter.Draw(moment, this.Seconds - moment.Start);
        }
    }

    private void Show(Moment? shown)
    {
        if (this.IsLoaded && shown is { } moment)
        {
            this.running.RemoveAll(m => !m.IsGlow && !moment.IsGlow);
            this.running.Add(moment);
            this.Pace = Pace.Smooth;
        }
    }

    private Moment? MomentOf(TableSignal signal, bool isOwn, string? hero) => signal.Kind switch
    {
        SignalKind.BattleStarted => this.Create(MomentKind.Battle, Tr("Battle!"), signal.Text, Hearth),
        SignalKind.RoundStarted => this.Create(MomentKind.Round, Tr($"Round {signal.Amount}"), string.Empty, Gold),
        SignalKind.BattleEnded when signal.Amount > 0 => this.Create(MomentKind.Victory, Tr("Victory!"), signal.Text, Gold),
        SignalKind.BattleEnded when signal.Amount < 0 => this.Create(MomentKind.Defeat, Tr("Defeat"), signal.Text, Blood),
        SignalKind.BattleEnded => this.Create(MomentKind.Over, Tr("The battle is over"), signal.Text, Gold),
        SignalKind.LevelUp => this.Create(MomentKind.LevelUp, Tr("Level up!"), Tr($"{signal.Text} reaches level {signal.Amount}"), Gold),
        SignalKind.Rest when signal.Amount > 0 => this.Create(MomentKind.LongRest, Tr("Long rest"), Tr("The night passes quietly."), Night),
        SignalKind.Rest => this.Create(MomentKind.ShortRest, Tr("Short rest"), Tr("A moment to catch your breath."), Hearth),
        SignalKind.TurnStarted when isOwn => this.Create(MomentKind.Turn, Tr("Your turn!"), hero ?? string.Empty, Gold),
        SignalKind.Down when hero is not null => this.Create(MomentKind.Fallen, Tr($"{hero} has fallen!"), Tr("Dying. Help is needed now."), Blood),
        SignalKind.Death when !isOwn && hero is not null => this.Create(MomentKind.Defeat, Tr($"{hero} is dead"), string.Empty, Blood),
        SignalKind.Stable when hero is not null => this.Create(MomentKind.Round, Tr($"{hero} is stable"), string.Empty, DamageTone.Heal),
        SignalKind.Revived when !isOwn && hero is not null => this.Create(MomentKind.Round, Tr($"{hero} is back!"), string.Empty, DamageTone.Heal),
        SignalKind.Damage when isOwn && signal.Amount > 0 => this.Create(MomentKind.Hurt, string.Empty, string.Empty, DamageTone.Of(signal.Text)),
        SignalKind.Heal or SignalKind.Revived when isOwn => this.Create(MomentKind.Healed, string.Empty, string.Empty, DamageTone.Heal),
        SignalKind.DeathSaveFailed or SignalKind.DeathSaveSucceeded when isOwn => this.Create(MomentKind.Dying, string.Empty, string.Empty, Blood),
        SignalKind.Death when isOwn => this.Create(MomentKind.Death, Tr("You have fallen"), string.Empty, Blood),
        _ => null,
    };

    private Moment Create(MomentKind kind, string title, string subtitle, Tone tone) => new(kind, this.Seconds, title, subtitle, tone);
}
