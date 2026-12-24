namespace Waygate.Core.Rules;

public sealed record ArmorProfile(int BaseArmorClass, int? DexterityCap = null, bool IsShield = false);
