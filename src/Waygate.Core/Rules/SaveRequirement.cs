namespace Waygate.Core.Rules;

public sealed record SaveRequirement(Ability Ability, int? Dc = null, bool HalvesDamage = false);
