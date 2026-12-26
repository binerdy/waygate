namespace Waygate.Infrastructure.LocalAi;

internal sealed record LocalAiState
{
    public Dictionary<LocalUse, InstalledProgram> Programs { get; init; } = [];

    public Dictionary<LocalUse, string> Models { get; init; } = [];

    public LocalAiState With(LocalUse use, InstalledProgram program) => this with { Programs = new Dictionary<LocalUse, InstalledProgram>(this.Programs) { [use] = program } };

    public LocalAiState With(LocalUse use, string modelId) => this with { Models = new Dictionary<LocalUse, string>(this.Models) { [use] = modelId } };
}
