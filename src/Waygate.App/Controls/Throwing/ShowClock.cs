namespace Waygate.App.Controls.Throwing;

internal sealed class ShowClock
{
    private const double Shortest = 1.8;
    private const double Suspense = 0.32;
    private const double SlowMotion = 0.42;

    private readonly double restAt;
    private readonly double pace;
    private readonly double slowFrom;
    private readonly double slowPace;

    public ShowClock(double restAt, bool isCritical)
    {
        this.restAt = restAt;
        this.pace = Math.Min(1, restAt / Shortest);
        this.slowFrom = isCritical ? restAt - Suspense : restAt;
        this.slowPace = isCritical ? SlowMotion : 1;
        this.RestShown = (this.slowFrom / this.pace) + ((restAt - this.slowFrom) / this.slowPace);
    }

    public double RestShown { get; }

    public double ToFlight(double shown)
    {
        if (shown >= this.RestShown)
        {
            return this.restAt + (shown - this.RestShown);
        }

        var brisk = shown * this.pace;
        return brisk <= this.slowFrom ? brisk : this.slowFrom + ((shown - (this.slowFrom / this.pace)) * this.slowPace);
    }
}
