namespace Waygate.Core.Catalog;

public static class EntryKind
{
    public const string Person = "Person";
    public const string Creature = "Creature";
    public const string Faction = "Faction";
    public const string Location = "Location";
    public const string Item = "Item";
    public const string Event = "Event";
    public const string Quest = "Quest";
    public const string Secret = "Secret";
    public const string Handout = "Handout";
    public const string Session = "Session";

    // Player characters take part in references and the graph without being catalog entries.
    public const string Hero = "Hero";

    public static IReadOnlyList<string> BuiltIn { get; } = [Person, Location, Faction, Item, Event, Quest, Secret, Creature, Handout, Session];
}
