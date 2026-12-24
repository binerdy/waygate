using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record ShowScene(SceneKind Kind, string? TargetId, string Caption, IReadOnlyList<string> CharacterIds) : Command;
