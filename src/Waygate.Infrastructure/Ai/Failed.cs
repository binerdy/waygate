namespace Waygate.Infrastructure.Ai;

public sealed record Failed(string Message) : AssistantEvent;
