using SkiaSharp;

namespace Waygate.App.Controls.Throwing;

internal sealed class Performance(DiceShow show)
{
    private const double HurriedPace = 1.3;

    private double shown;
    private double leaveAt = double.MaxValue;

    public DiceShow Show { get; } = show;

    public bool IsLeaving => this.shown >= this.leaveAt;

    public bool IsOver => this.shown >= this.leaveAt + DiceShow.FadeTime;

    public bool Advance(double seconds, bool isHurried)
    {
        var before = this.shown;
        this.shown += seconds * (isHurried ? HurriedPace : 1);
        var leave = this.Show.SettledAt + this.Show.Hold(isHurried);
        if (this.leaveAt > this.shown && this.shown >= leave)
        {
            this.leaveAt = this.shown;
        }

        return before < this.Show.SettledAt && this.shown >= this.Show.SettledAt;
    }

    public void Draw(SKCanvas canvas, SKSize size) => this.Show.Draw(canvas, size, this.shown, this.leaveAt);
}
