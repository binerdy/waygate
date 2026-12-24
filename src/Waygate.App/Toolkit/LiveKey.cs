using System.Collections;

namespace Waygate.App.Toolkit;

// Documents are immutable, so comparing the ones a section shows is enough to know whether it is stale.
public sealed class LiveKey : IEquatable<LiveKey>
{
    private readonly List<object?> parts = [];

    public static LiveKey Of(params object?[] parts)
    {
        var key = new LiveKey();
        foreach (var part in parts)
        {
            key.Add(part);
        }

        return key;
    }

    public bool Equals(LiveKey? other) => other is not null && this.parts.Count == other.parts.Count && !this.parts.Where((p, i) => !Equals(p, other.parts[i])).Any();

    public override bool Equals(object? obj) => this.Equals(obj as LiveKey);

    public override int GetHashCode() => this.parts.Count;

    private void Add(object? part)
    {
        if (part is IEnumerable many and not string)
        {
            this.parts.Add("[");
            foreach (var one in many)
            {
                this.Add(one);
            }

            this.parts.Add("]");
            return;
        }

        this.parts.Add(part);
    }
}
