namespace Waygate.Infrastructure.Ai;

public sealed record ToolUsed(string Name, string Summary) : AssistantEvent;
