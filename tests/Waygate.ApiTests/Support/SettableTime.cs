namespace Waygate.ApiTests.Support;

internal sealed class SettableTime : TimeProvider
{
    private DateTimeOffset now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public void Pass(TimeSpan span) => this.now += span;

    public override DateTimeOffset GetUtcNow() => this.now;

    public override long GetTimestamp() => this.now.UtcTicks;
}
