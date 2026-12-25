using System.Text.Json.Serialization;

namespace Waygate.Core.Rules;

public sealed record RuleFeature
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public int Level { get; init; } = 1;

    public string Text { get; init; } = string.Empty;

    public ActionDefinition? Action { get; init; }

    // What comes into play by itself or is offered when its moment comes.
    public IReadOnlyList<ActionDefinition> Triggers { get; init; } = [];

    [JsonIgnore]
    public IEnumerable<ActionDefinition> AllActions => this.Action is null ? this.Triggers : this.Triggers.Prepend(this.Action);

    public FeatureChoice? Choice { get; init; }

    public FeatureEffect? Effect { get; init; }

    public ResourceDefinition? Resource { get; init; }
}
