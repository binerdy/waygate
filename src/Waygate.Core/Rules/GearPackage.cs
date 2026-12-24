namespace Waygate.Core.Rules;

// An item that is listed twice is carried twice.
public sealed record GearPackage(string Name, IReadOnlyList<string> ItemIds);
