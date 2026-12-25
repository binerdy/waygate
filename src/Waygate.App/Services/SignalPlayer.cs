using Waygate.App.Controls;
using Waygate.App.Sounds;
using Waygate.App.Theming;
using Waygate.App.Views;
using Waygate.Core.Battles;
using Waygate.Core.Dice;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

// Plays dice and battle animations one after another and holds back their results until they are seen.
public sealed class SignalPlayer
{
    private static readonly TimeSpan LongestThrow = TimeSpan.FromSeconds(6);

    private readonly GameContext game;
    private readonly DiceStage stage;
    private readonly MomentStage moments;
    private readonly Queue<IReadOnlyList<TableSignal>> waiting = [];
    private readonly HashSet<string> flying = [];
    private TaskCompletionSource landed = new();
    private bool isPlaying;

    public SignalPlayer(GameContext game, DiceStage stage, MomentStage moments)
    {
        this.game = game;
        this.stage = stage;
        this.moments = moments;
        game.Signalled += this.OnSignalled;
        stage.Settled += this.OnSettled;
    }

    public event EventHandler<AnimatedEventArgs>? Animated;

    public void Stop()
    {
        this.game.Signalled -= this.OnSignalled;
        this.stage.Settled -= this.OnSettled;
        this.landed.TrySetResult();
    }

    private static TimeSpan DurationOf(TableSignal signal) => TimeSpan.FromMilliseconds(signal.Kind switch
    {
        SignalKind.Move => 120 + (110 * Math.Min(12, signal.Path.Count)),
        SignalKind.Strike or SignalKind.Miss or SignalKind.Cast or SignalKind.Area => 420,
        SignalKind.Damage or SignalKind.Heal or SignalKind.Down or SignalKind.Condition => 350,
        SignalKind.DeathSaveSucceeded or SignalKind.DeathSaveFailed => 900,
        SignalKind.Death or SignalKind.Revived or SignalKind.Stable => 1200,
        SignalKind.BattleStarted or SignalKind.BattleEnded => 1900,
        SignalKind.LevelUp or SignalKind.Rest => 2600,
        SignalKind.RoundStarted => 500,
        SignalKind.TurnStarted => 60,
        _ => 260,
    });

    private static SoundKind? VerdictOf(IEnumerable<DiceThrow> thrown) => thrown.Select(t => t.Roll.Natural).FirstOrDefault(n => n is 1 or 20) switch
    {
        20 => SoundKind.Triumph,
        1 => SoundKind.Disaster,
        _ => null,
    };

    private async void OnSignalled(object? sender, SignalsEventArgs e)
    {
        this.waiting.Enqueue(e.Signals);
        if (this.isPlaying)
        {
            return;
        }

        this.isPlaying = true;
        try
        {
            while (this.waiting.TryDequeue(out var signals))
            {
                try
                {
                    await this.PlayAsync(signals);
                }
                finally
                {
                    this.game.Release();
                }
            }
        }
        finally
        {
            this.isPlaying = false;
        }
    }

    private async Task PlayAsync(IReadOnlyList<TableSignal> signals)
    {
        var i = 0;
        while (i < signals.Count)
        {
            if (signals[i].Throw is null)
            {
                var fighter = this.FighterOf(signals[i]);
                var isOwn = fighter?.CharacterId is { } id && this.IsOwn(id);
                this.Sound(SignalSounds.Of(signals[i], isOwn));
                this.moments.Play(signals[i], isOwn, fighter?.CharacterId is null ? null : fighter.Name);
                this.NoticeClearField(signals[i], fighter);
                this.Animated?.Invoke(this, new AnimatedEventArgs(signals[i]));
                await Task.Delay(DurationOf(signals[i]));
                i++;
                continue;
            }

            var thrown = signals.Skip(i).TakeWhile(s => s.Throw is not null).Select(s => s.Throw!).ToList();
            await this.ThrowAsync(thrown);
            i += thrown.Count;
        }
    }

    private async Task ThrowAsync(List<DiceThrow> thrown)
    {
        this.landed = new TaskCompletionSource();
        this.flying.Clear();
        this.flying.UnionWith(thrown.Select(t => t.Id));
        this.Sound(SoundKind.Dice);
        foreach (var dice in thrown)
        {
            this.stage.Throw(dice, dice.CharacterId is { } id ? this.IsOwn(id) : this.game.IsDungeonMaster);
        }

        try
        {
            await this.landed.Task.WaitAsync(LongestThrow);
        }
        catch (TimeoutException)
        {
            // A die that never reports back must not hold up the game.
        }

        this.Sound(VerdictOf(thrown));
    }

    private Combatant? FighterOf(TableSignal signal) => this.game.Session.State.Get<Battle>(signal.BattleId)?.Find(signal.TargetId ?? signal.SourceId);

    private bool IsOwn(string characterId) => this.game.OwnHeroes.Any(h => h.Id == characterId);

    private void NoticeClearField(TableSignal signal, Combatant? fighter)
    {
        if (signal.Kind is SignalKind.Down or SignalKind.Death && fighter is { Side: Side.Foes, CharacterId: null } && this.game.Session.State.Get<Battle>(signal.BattleId) is { Status: BattleStatus.Running } battle && BattleView.IsWon(battle))
        {
            this.moments.ClearField();
        }
    }

    private void Sound(SoundKind? kind)
    {
        if (kind is { } wanted)
        {
            this.game.Services.Sounds.Play(wanted, ThemeService.Current.Id);
        }
    }

    private void OnSettled(object? sender, DiceSettledEventArgs e)
    {
        this.flying.Remove(e.Throw.Id);
        if (this.flying.Count == 0)
        {
            this.landed.TrySetResult();
        }
    }
}
