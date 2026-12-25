namespace Waygate.Infrastructure.Bundles;

public sealed record BundleOffer
{
    public required string Id { get; init; }

    public required string File { get; init; }

    public string Theme { get; init; } = "tavern";

    public required long Size { get; init; }

    public required string Sha256 { get; init; }

    // By language; English is always there.
    public required IReadOnlyDictionary<string, BundleText> Texts { get; init; }

    public double Megabytes => Math.Round(this.Size / 1_000_000.0, 1);

    public BundleText TextIn(string language) => this.Texts.GetValueOrDefault(language) ?? this.Texts["en"];
}
