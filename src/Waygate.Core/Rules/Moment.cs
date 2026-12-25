namespace Waygate.Core.Rules;

// When something a hero or creature carries comes into play, seen from whoever carries it.
public enum Moment
{
    None,
    AnyRoll,
    Check,
    CheckFails,
    SavingThrow,
    SaveFails,
    Attacks,
    Attacked,
    AttackHits,
    AttackMisses,
    WhenHit,
    WhenMissed,
    WhenDamaged,
    WhenFalling,
    FoeFalls,
    AllyAttacked,
    AllyHit,
    AllyFalls,
    LeavesReach,
    EntersReach,
    FoeCasts,
    TurnStarts,
    BattleStarts,
}
