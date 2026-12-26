namespace Waygate.Infrastructure.LocalAi;

internal sealed record ProgramRelease(string Version, Uri Address, string Sha256, long Size);
