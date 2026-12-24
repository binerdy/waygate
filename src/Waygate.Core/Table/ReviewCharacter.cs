using Waygate.Core.Characters;

namespace Waygate.Core.Table;

public sealed record ReviewCharacter(string CharacterId, bool IsApproved, IReadOnlyList<ReviewComment> NewComments) : Command;
