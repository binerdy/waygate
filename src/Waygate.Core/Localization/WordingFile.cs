namespace Waygate.Core.Localization;

public sealed record WordingFile
{
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Sentences { get; init; } = new Dictionary<string, string>();
}
