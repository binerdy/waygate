using Waygate.Core.Characters;

namespace Waygate.Core.Table;

public sealed record ReviewHeroChange(string CharacterId, int Version, bool IsApproved, IReadOnlyList<ReviewComment> NewComments) : Command;
