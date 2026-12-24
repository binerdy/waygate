namespace Waygate.Infrastructure.Storage;

public sealed record PlaythroughFile(string Name, DateTimeOffset PlayedAt, IReadOnlyList<string> Characters);
