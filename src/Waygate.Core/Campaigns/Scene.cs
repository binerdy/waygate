namespace Waygate.Core.Campaigns;

public sealed record Scene : Document
{
    public const string FixedId = "scene";

    public Scene() => this.Id = FixedId;

    public SceneKind Kind { get; init; }

    public string? TargetId { get; init; }

    public string Caption { get; init; } = string.Empty;

    // Empty means everyone at the table.
    public IReadOnlyList<string> CharacterIds { get; init; } = [];
}
