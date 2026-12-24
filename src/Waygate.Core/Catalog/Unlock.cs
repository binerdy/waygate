namespace Waygate.Core.Catalog;

public sealed record Unlock(string PartId, string CharacterId)
{
    public const string Name = "name";
}
