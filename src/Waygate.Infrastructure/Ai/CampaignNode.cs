namespace Waygate.Infrastructure.Ai;

internal sealed record CampaignNode(string Id, string Name, string Alias, string Kind)
{
    public bool IsCalled(string name) => this.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || (this.Alias.Length > 0 && this.Alias.Equals(name, StringComparison.OrdinalIgnoreCase));

    public override string ToString() => $"{this.Name} (id: {this.Id}, {this.Kind})";
}
