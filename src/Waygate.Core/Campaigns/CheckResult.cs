using Waygate.Core.Dice;

namespace Waygate.Core.Campaigns;

public sealed record CheckResult(string CharacterId, DiceRoll Roll, bool? IsSuccess, bool IsPhysical = false, bool IsOverridden = false);
