namespace Waygate.Core.Characters;

public sealed record SlotLine(int Level, int Maximum, int Used)
{
    public int Left => Math.Max(0, this.Maximum - this.Used);
}
