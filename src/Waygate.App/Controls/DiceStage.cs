using SkiaSharp;
using Waygate.App.Controls.Throwing;
using Waygate.App.Theming;
using Waygate.Core.Dice;

namespace Waygate.App.Controls;

public sealed partial class DiceStage : AnimatedCanvas
{
    private const double LongestStep = 0.05;

    private readonly WaitingThrows queue = new();
    private readonly List<Performance> running = [];
    private bool isPreparing;
    private double last;

    public DiceStage() => this.IsHitTestVisible = false;

    public event EventHandler<DiceSettledEventArgs>? Settled;

    public void Throw(DiceThrow diceThrow, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(diceThrow);
        if (!this.IsLoaded || diceThrow.Roll.Dice.Count == 0)
        {
            this.Settled?.Invoke(this, new DiceSettledEventArgs(diceThrow));
            return;
        }

        this.queue.Add(diceThrow, isOwn);

        // Throws of one group arrive within the same tick and should be seen together.
        this.DispatcherQueue.TryEnqueue(() => _ = this.StartNextAsync());
    }

    protected override void OnThemeChanged()
    {
        var palette = ThemeService.Current;
        _ = Task.Run(() => DiceShow.Prepare(palette));
    }

    protected override void Advance()
    {
        var now = this.Seconds;
        var step = Math.Min(LongestStep, now - this.last);
        this.last = now;
        foreach (var thrown in this.running.Where(p => p.Advance(step, this.queue.Count > 0)).SelectMany(p => p.Show.Throws).ToList())
        {
            this.Settled?.Invoke(this, new DiceSettledEventArgs(thrown));
        }

        this.running.RemoveAll(p => p.IsOver);
        _ = this.StartNextAsync();
        this.Pace = this.running.Count > 0 ? Pace.Smooth : Pace.Still;
    }

    protected override void Paint(SKCanvas canvas, SKSize size)
    {
        foreach (var performance in this.running)
        {
            performance.Draw(canvas, size);
        }
    }

    private async Task StartNextAsync()
    {
        if (this.isPreparing || this.queue.Count == 0 || this.running.Exists(p => !p.IsLeaving && !(this.queue.IsOwnNext && p.Show.IsSmall)))
        {
            return;
        }

        this.isPreparing = true;
        var isSmall = !this.queue.IsOwnNext;
        var throws = this.queue.Take();
        var palette = ThemeService.Current;
        var show = await Task.Run(() => new DiceShow(throws, palette, isSmall));
        this.isPreparing = false;
        this.running.Add(new Performance(show));
        if (this.Pace == Pace.Still)
        {
            this.last = this.Seconds;
            this.Pace = Pace.Smooth;
        }
    }
}
