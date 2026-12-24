using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Boards;

internal sealed record ConditionMark(string Icon, Tone Tone)
{
    private static readonly Dictionary<string, ConditionMark> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["blinded"] = new("🙈", new Tone(0.42, 0.42, 0.5)),
        ["charmed"] = new("💗", new Tone(0.85, 0.35, 0.6)),
        ["deafened"] = new("🔇", new Tone(0.4, 0.45, 0.55)),
        ["exhaustion"] = new("🥱", new Tone(0.55, 0.45, 0.3)),
        ["frightened"] = new("😱", new Tone(0.5, 0.35, 0.75)),
        ["grappled"] = new("✊", new Tone(0.65, 0.42, 0.25)),
        ["incapacitated"] = new("🚫", new Tone(0.5, 0.5, 0.5)),
        ["invisible"] = new("👻", new Tone(0.4, 0.6, 0.75)),
        ["paralyzed"] = new("⚡", new Tone(0.75, 0.6, 0.2)),
        ["petrified"] = new("🗿", new Tone(0.5, 0.5, 0.48)),
        ["poisoned"] = new("🤢", new Tone(0.3, 0.6, 0.25)),
        ["prone"] = new("⏬", new Tone(0.45, 0.42, 0.4)),
        ["restrained"] = new("⛓", new Tone(0.45, 0.5, 0.55)),
        ["stunned"] = new("💫", new Tone(0.75, 0.6, 0.25)),
        ["unconscious"] = new("💤", new Tone(0.3, 0.4, 0.65)),
        ["concentration"] = new("🌀", new Tone(0.3, 0.5, 0.8)),
    };

    public static ConditionMark Of(string condition) =>
        Known.TryGetValue(condition, out var mark) ? mark : new ConditionMark(string.Concat(condition.Take(1)).ToUpperInvariant().PadRight(1, '?'), new Tone(0.5, 0.4, 0.65));
}
