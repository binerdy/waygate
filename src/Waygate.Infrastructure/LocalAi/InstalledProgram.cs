namespace Waygate.Infrastructure.LocalAi;

// "Previous" stays until the newer version has started once; "refused" is a version that did not start.
internal sealed record InstalledProgram(string Version, string? Previous = null, string? Refused = null, DateTimeOffset SearchedAt = default);
