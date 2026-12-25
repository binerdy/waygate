namespace Waygate.Core.Characters;

// Either one value that became another, or a list with what came and what went.
public sealed record HeroDifference(string Field, string Before, string After, IReadOnlyList<string> Added, IReadOnlyList<string> Removed)
{
    public bool IsList => this.Added.Count + this.Removed.Count > 0;
}
