using Waygate.App.Controls;
using Waygate.App.Sounds;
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
    private readonly Queue<IReadOnlyList<TableSignal>> waiting = [];
    private readonly HashSet<string> flying = [];
    private TaskCompletionSource landed = new();
    private bool isPlaying;

    public SignalPlayer(GameContext game, DiceStage stage)
    {
        this.game = game;
        this.stage = stage;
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
        SignalKind.Strike or SignalKind.Miss => 420,
        SignalKind.Damage or SignalKind.Heal or SignalKind.Down => 350,
        _ => 60,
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
                this.Sound(this.SoundOf(signals[i]));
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
            this.stage.Throw(dice);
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

    private SoundKind? SoundOf(TableSignal signal) => signal.Kind switch
    {
        SignalKind.Damage => SoundKind.Hit,
        SignalKind.Miss => SoundKind.Miss,
        SignalKind.Heal => SoundKind.Heal,
        SignalKind.Down => SoundKind.Disaster,
        SignalKind.TurnStarted when this.IsOwn(signal) => SoundKind.Turn,
        _ => null,
    };

    private bool IsOwn(TableSignal signal)
    {
        var battle = this.game.Session.State.Get<Battle>(signal.BattleId);
        var fighter = battle?.Find(signal.TargetId ?? signal.SourceId);
        return fighter?.CharacterId is { } id && this.game.OwnHeroes.Any(h => h.Id == id);
    }

    private void Sound(SoundKind? kind)
    {
        if (kind is { } wanted)
        {
            this.game.Services.Sounds.Play(wanted);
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
