namespace Waygate.Core.Table;

public sealed record SuggestWay(string CheckId, string CharacterId, string Text) : Command;
