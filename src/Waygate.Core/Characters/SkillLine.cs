using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed record SkillLine(string Id, string Name, Ability Ability, int Bonus, bool IsProficient, bool IsExpert);
