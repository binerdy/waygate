using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Boards;

internal sealed record ConditionMark(string Icon, Tone Tone, Sprite Sprite = Sprite.Glow)
{
    private static readonly Dictionary<string, ConditionMark> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["blinded"] = new("🙈", new Tone(0.42, 0.42, 0.5), Sprite.Puff),
        ["charmed"] = new("💗", new Tone(0.85, 0.35, 0.6), Sprite.Heart),
        ["deafened"] = new("🔇", new Tone(0.4, 0.45, 0.55), Sprite.Bubble),
        ["exhaustion"] = new("🥱", new Tone(0.55, 0.45, 0.3), Sprite.Drop),
        ["frightened"] = new("😱", new Tone(0.5, 0.35, 0.75), Sprite.Drop),
        ["grappled"] = new("✊", new Tone(0.65, 0.42, 0.25), Sprite.Link),
        ["incapacitated"] = new("🚫", new Tone(0.5, 0.5, 0.5), Sprite.Puff),
        ["invisible"] = new("👻", new Tone(0.4, 0.6, 0.75), Sprite.Star),
        ["paralyzed"] = new("⚡", new Tone(0.75, 0.6, 0.2), Sprite.Bolt),
        ["petrified"] = new("🗿", new Tone(0.5, 0.5, 0.48), Sprite.Shard),
        ["poisoned"] = new("🤢", new Tone(0.3, 0.6, 0.25), Sprite.Bubble),
        ["prone"] = new("⏬", new Tone(0.45, 0.42, 0.4), Sprite.Puff),
        ["restrained"] = new("⛓", new Tone(0.45, 0.5, 0.55), Sprite.Link),
        ["stunned"] = new("💫", new Tone(0.75, 0.6, 0.25), Sprite.Star),
        ["unconscious"] = new("💤", new Tone(0.3, 0.4, 0.65), Sprite.Zed),
        ["concentration"] = new("🌀", new Tone(0.3, 0.5, 0.8), Sprite.Glow),
    };

    public static ConditionMark Of(string condition) =>
        Known.TryGetValue(condition, out var mark) ? mark : new ConditionMark(string.Concat(condition.Take(1)).ToUpperInvariant().PadRight(1, '?'), new Tone(0.5, 0.4, 0.65));
}
