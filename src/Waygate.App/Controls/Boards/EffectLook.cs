using Waygate.App.Controls.Painting;
using Waygate.Core.Battles;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed record EffectLook(Tone Tone, BurstPattern Pattern, Sprite Sprite, int Count)
{
    private static readonly Tone Steel = new(0.8, 0.88, 0.98);
    private static readonly Tone Gold = new(1, 0.84, 0.42);
    private static readonly Tone Pale = new(0.86, 0.88, 0.92);
    private static readonly Tone Calm = new(0.45, 0.68, 1);
    private static readonly Tone Good = new(0.5, 0.95, 0.62);
    private static readonly Tone Bad = new(0.95, 0.3, 0.26);
    private static readonly Tone Dust = new(0.62, 0.55, 0.47);
    private static readonly EffectLook Nothing = new(Pale, BurstPattern.None, Sprite.Glow, 0);

    public double Ring { get; init; }

    public string Word { get; init; } = string.Empty;

    public bool IsNumber { get; init; }

    public bool IsStruckOut { get; init; }

    // Seconds until the word and the burst appear.
    public double Delay { get; init; }

    public static EffectLook Of(BoardEffect effect) => effect.Kind switch
    {
        SignalKind.Damage => OfDamage(effect.Style.Length > 0 ? effect.Style : effect.Text) with { Ring = 0.8, Word = effect.Amount.ToString(Words.Culture), IsNumber = true },
        SignalKind.Heal => new(DamageTone.Heal, BurstPattern.Rise, Sprite.Star, 20) { Ring = 0.9, Word = string.Create(Words.Culture, $"+{effect.Amount}"), IsNumber = true },
        SignalKind.Strike when effect.IsCritical => new(Gold, BurstPattern.Outward, Sprite.Star, 26) { Word = Tr("Critical hit!"), Delay = BoardTimeline.Contact },
        SignalKind.Miss => Nothing with { Word = Tr("Miss"), Delay = BoardTimeline.Contact },
        SignalKind.Down => new(Dust, BurstPattern.Dust, Sprite.Puff, 18) { Ring = 0.9 },
        SignalKind.Condition => OfCondition(effect.Text) with { Ring = 0.8, Word = NamesOf(effect.Text) },
        SignalKind.ConditionEnded => new(Pale, BurstPattern.Outward, Sprite.Drop, 12) { Word = NamesOf(effect.Text), IsStruckOut = true },
        SignalKind.TurnStarted => Nothing with { Tone = Gold, Ring = 1 },
        SignalKind.Cast => new(Magic(effect), BurstPattern.Swirl, SpriteOf(effect.Style), 22) { Word = Read(effect.Text) },
        SignalKind.Defence => new(Steel, BurstPattern.Dome, Sprite.Shard, 14) { Word = Read(effect.Text), Delay = 0.25 },
        SignalKind.Shield => new(Calm, BurstPattern.Dome, Sprite.Shard, 18) { Ring = 0.6, Word = effect.Amount switch { > 0 => $"+{effect.Amount}", < 0 => Tr($"{-effect.Amount} absorbed"), _ => string.Empty } },
        SignalKind.Saved => new(Good, BurstPattern.Dome, Sprite.Star, 14) { Ring = 0.6, Word = Tr("Saved") },
        SignalKind.NotSaved => new(Bad, BurstPattern.Fall, Sprite.Drop, 14) { Word = Tr("Failed") },
        SignalKind.Focus => new(Calm, BurstPattern.Swirl, Sprite.Glow, 16) { Ring = 0.7, Word = Tr("Concentrating") },
        SignalKind.FocusLost => new(Calm, BurstPattern.Outward, Sprite.Shard, 18) { Word = Tr("Concentration lost") },
        SignalKind.Reaction => new(Gold, BurstPattern.Outward, Sprite.Star, 10) { Ring = 0.9, Word = Read(effect.Text) },
        SignalKind.Maneuver => OfManeuver(effect.Style) with { Word = Read(effect.Text) },
        SignalKind.DeathSaveSucceeded => new(Good, BurstPattern.Rise, Sprite.Heart, 8) { Ring = 0.9, Word = Tr($"Success {effect.Amount} of 3") },
        SignalKind.DeathSaveFailed => new(Bad, BurstPattern.Fall, Sprite.Heart, 8) { Ring = 0.9, Word = Tr($"Failure {effect.Amount} of 3") },
        SignalKind.Stable => new(Good, BurstPattern.Dome, Sprite.Heart, 12) { Ring = 0.8, Word = Tr("Stable") },
        SignalKind.Revived => new(Gold, BurstPattern.Rise, Sprite.Star, 30) { Ring = 1, Word = Tr("Back on their feet!") },
        SignalKind.Death => new(new Tone(0.75, 0.82, 0.95), BurstPattern.Rise, Sprite.Puff, 16) { Ring = 0.7, Word = Tr("Fallen") },
        _ => Nothing,
    };

    public static Sprite SpriteOf(string damage) => damage.ToUpperInvariant() switch
    {
        "FIRE" => Sprite.Flame,
        "COLD" or "FORCE" => Sprite.Shard,
        "LIGHTNING" => Sprite.Bolt,
        "ACID" or "POISON" => Sprite.Bubble,
        "NECROTIC" => Sprite.Puff,
        "RADIANT" => Sprite.Star,
        "PSYCHIC" => Sprite.Rune,
        _ => Sprite.Drop,
    };

    private static string NamesOf(string list) => string.Join(", ", list.Split(", ").Select(ConditionNames.Of));

    private static Tone Magic(BoardEffect effect) => effect.Style.Length > 0 ? DamageTone.Of(effect.Style) : new Tone(0.72, 0.62, 1);

    private static EffectLook OfDamage(string type) => new(DamageTone.Of(type), PatternOf(type), SpriteOf(type), 28);

    private static BurstPattern PatternOf(string type) => type.ToUpperInvariant() switch
    {
        "FIRE" or "ACID" or "POISON" => BurstPattern.Rise,
        "NECROTIC" => BurstPattern.Gather,
        "PSYCHIC" => BurstPattern.Swirl,
        "RADIANT" => BurstPattern.Fall,
        _ => BurstPattern.Outward,
    };

    private static EffectLook OfCondition(string list)
    {
        var name = list.Split(", ")[0];
        return new(Tone.Mix(ConditionMark.Of(name).Tone, Tone.White, 0.2), BurstPattern.Gather, ConditionMark.Of(name).Sprite, 16);
    }

    private static EffectLook OfManeuver(string id) => id switch
    {
        BasicActions.Dash => new(Dust, BurstPattern.Dust, Sprite.Puff, 14),
        BasicActions.Disengage => new(Pale, BurstPattern.Dust, Sprite.Puff, 10),
        BasicActions.Dodge => new(Steel, BurstPattern.Dome, Sprite.Star, 12) { Ring = 0.6 },
        BasicActions.Help => new(Gold, BurstPattern.Rise, Sprite.Heart, 8) { Ring = 0.7 },
        BasicActions.Hide => new(new Tone(0.3, 0.32, 0.4), BurstPattern.Gather, Sprite.Puff, 22),
        BasicActions.StandUp => new(Dust, BurstPattern.Dust, Sprite.Puff, 12) { Ring = 0.6 },
        _ => new(Gold, BurstPattern.Outward, Sprite.Star, 10) { Ring = 0.6 },
    };
}
