using Waygate.Core.Dice;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Services;

public sealed record AppSettings
{
    public string Name { get; init; } = string.Empty;

    public string MemberId { get; init; } = string.Empty;

    public string PrivateKey { get; init; } = string.Empty;

    // Proves who a player is to campaigns they joined before key pairs existed.
    public string Secret { get; init; } = string.Empty;

    public string DiceSkinId { get; init; } = DiceSkin.DefaultId;

    public string ThemeId { get; init; } = "tavern";

    public string Language { get; init; } = string.Empty;

    public bool HasSound { get; init; } = true;

    public IReadOnlyDictionary<string, bool> Folds { get; init; } = new Dictionary<string, bool>();

    public string TriedUpdate { get; init; } = string.Empty;

    public AiSettings Ai { get; init; } = new();
}
