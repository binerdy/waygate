using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed record ResourceLine(string Id, string Name, int Maximum, int Used, RestKind Recovery)
{
    public int Left => Math.Max(0, this.Maximum - this.Used);
}
