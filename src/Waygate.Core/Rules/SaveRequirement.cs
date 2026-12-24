namespace Waygate.Core.Rules;

// Without a fixed Dc it is the one of the spells, or 8 + proficiency + DcFrom.
public sealed record SaveRequirement(Ability Ability, int? Dc = null, bool HalvesDamage = false, Ability? DcFrom = null);
