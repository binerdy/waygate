using Waygate.App.Sounds;
using Waygate.Core.Battles;
using Waygate.Core.Table;

namespace Waygate.App.Services;

internal static class SignalSounds
{
    public static SoundKind? Of(TableSignal signal, bool isOwn) => signal.Kind switch
    {
        SignalKind.Move => signal.Path.Count > 1 ? SoundKind.Steps : null,
        SignalKind.Strike when signal.IsCritical => SoundKind.Critical,
        SignalKind.Strike => SoundKind.Shot,
        SignalKind.Damage => OfDamage(signal.Text),
        SignalKind.Area => OfDamage(signal.Style),
        SignalKind.Miss => SoundKind.Miss,
        SignalKind.Heal => SoundKind.Heal,
        SignalKind.Down => SoundKind.Down,
        SignalKind.TurnStarted => isOwn ? SoundKind.Turn : null,
        SignalKind.Cast => SoundKind.Cast,
        SignalKind.Defence => SoundKind.Resisted,
        SignalKind.Shield => SoundKind.Shield,
        SignalKind.Saved => SoundKind.Saved,
        SignalKind.NotSaved => SoundKind.NotSaved,
        SignalKind.Condition => SoundKind.Condition,
        SignalKind.ConditionEnded => SoundKind.ConditionEnded,
        SignalKind.Focus => SoundKind.Focus,
        SignalKind.FocusLost => SoundKind.FocusLost,
        SignalKind.Reaction => SoundKind.Reaction,
        SignalKind.Maneuver => OfManeuver(signal.Style),
        SignalKind.DeathSaveSucceeded => SoundKind.HeartHolds,
        SignalKind.DeathSaveFailed => SoundKind.HeartFails,
        SignalKind.Stable => SoundKind.Stable,
        SignalKind.Revived => SoundKind.Revived,
        SignalKind.Death => SoundKind.Death,
        SignalKind.BattleStarted => SoundKind.BattleStart,
        SignalKind.RoundStarted => SoundKind.Round,
        SignalKind.BattleEnded => signal.Amount switch { > 0 => SoundKind.Victory, < 0 => SoundKind.Defeat, _ => SoundKind.BattleOver },
        SignalKind.LevelUp => SoundKind.LevelUp,
        SignalKind.Rest => signal.Amount > 0 ? SoundKind.LongRest : SoundKind.ShortRest,
        _ => null,
    };

    private static SoundKind OfDamage(string type) => type.ToUpperInvariant() switch
    {
        "FIRE" => SoundKind.Fire,
        "COLD" => SoundKind.Cold,
        "LIGHTNING" => SoundKind.Lightning,
        "THUNDER" => SoundKind.Thunder,
        "ACID" => SoundKind.Acid,
        "POISON" => SoundKind.Poison,
        "NECROTIC" => SoundKind.Necrotic,
        "RADIANT" => SoundKind.Radiant,
        "PSYCHIC" => SoundKind.Psychic,
        "FORCE" => SoundKind.Force,
        "SLASHING" => SoundKind.Slash,
        "PIERCING" => SoundKind.Pierce,
        _ => SoundKind.Blunt,
    };

    private static SoundKind OfManeuver(string id) => id switch
    {
        BasicActions.Dash => SoundKind.Dash,
        BasicActions.Hide => SoundKind.Hide,
        BasicActions.Help => SoundKind.Help,
        BasicActions.StandUp => SoundKind.StandUp,
        _ => SoundKind.Dodge,
    };
}
