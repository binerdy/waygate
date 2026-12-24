using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class CatalogTests
{
    private readonly TestTable table = new();

    [Fact]
    public void TheGraphConnectsPlacesRelationsAndMentions()
    {
        this.PrepareTown();

        var graph = CampaignGraph.Build(this.table.State);

        Assert.Contains(new GraphEdge("town", "inn", CampaignGraph.ContainsLabel, false), graph.Edges);
        Assert.Contains(new GraphEdge("keeper", "inn", "owns", false), graph.Edges);
        Assert.Contains(new GraphEdge("inn", "anna", string.Empty, true), graph.Edges);
        Assert.Contains(graph.Nodes, n => n is { Id: "anna", Kind: EntryKind.Hero });
    }

    [Fact]
    public void AGraphFromOneEntryStopsAtTheChosenDistance()
    {
        this.PrepareTown();

        var near = CampaignGraph.Build(this.table.State, "town", 1);

        Assert.Equal(["town", "inn"], near.Nodes.Select(n => n.Id));
        Assert.Equal(2, CampaignGraph.Build(this.table.State, "town").Nodes.Single(n => n.Id == "keeper").Distance);
    }

    [Fact]
    public void AWrittenReferenceWinsOverAMentionInText()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "a", Name = "A" }));
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "b", Name = "B", Relations = [new Relation { TargetId = "a", Label = "hates" }], Snippets = [new Snippet { Text = "Again @[A](a)" }] }));

        Assert.Equal([new GraphEdge("b", "a", "hates", false)], CampaignGraph.Build(this.table.State).Edges);
    }

    [Fact]
    public void ReferencesSurviveEditing()
    {
        const string stored = "Ask @[Mara (the tall)](mara) about @[Harrow](harrow).";
        var names = ReferenceText.NamesIn(stored);

        var shown = ReferenceText.ToEditable(stored);

        Assert.Equal("Ask @[Mara (the tall)] about @[Harrow].", shown);
        Assert.Equal(stored, ReferenceText.FromEditable(shown, names.GetValueOrDefault));
        Assert.Equal("Ask Somebody.", ReferenceText.FromEditable("Ask @[Somebody].", _ => null));
        Assert.Equal("Ask Mara (the tall) about Harrow.", ReferenceText.ToPlainText(stored));
    }

    [Fact]
    public void AnUnnamedEntryIsShownAsUnknown()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "town", Kind = EntryKind.Location, Name = "Harrowmere", Snippets = [new Snippet { Id = "s", Text = "It rains." }] }));
        this.table.Dm(new SetUnlocks("town", ["s"], ["anna"]));

        Assert.Equal("Unknown Location", ((CatalogEntry)this.table.ViewOf(TestTable.AnnaMember)["town"]).Name);
    }

    [Fact]
    public void AcceptingASuggestionKeepsWhatTheDungeonMasterWrote()
    {
        var suggested = new CatalogEntry { Id = "inn", Name = "Other name", Tags = ["new"], Snippets = [new Snippet { Id = "old", Text = "Overwritten?" }, new Snippet { Id = "added", Text = "A cellar." }] };
        var proposal = new Proposal { Entry = suggested };

        var merged = proposal.ApplyTo(new CatalogEntry { Id = "inn", Name = "The Inn", Tags = ["town"], Snippets = [new Snippet { Id = "old", Text = "Mine" }] });

        Assert.Equal("The Inn", merged.Name);
        Assert.Equal(["town", "new"], merged.Tags);
        Assert.Equal(["Mine", "A cellar."], merged.Snippets.Select(s => s.Text));
        Assert.Same(suggested, proposal.ApplyTo(null));
    }

    [Fact]
    public void APackKeepsTheWorkingVersionOfASpellItOnlyMentions()
    {
        var pack = new RulePack
        {
            Id = "own",
            Name = "Own",
            Spells = [new Spell { Id = "burst", Name = "Burst", Level = 3, Classes = ["captain"], Action = new ActionDefinition { Id = "burst", Name = "Burst", Automation = Automation.Text } }],
        }.Over(TestPack.Create());

        var burst = pack.FindSpell("burst")!;

        Assert.Equal(Automation.Full, burst.Action.Automation);
        Assert.Equal(3, burst.Level);
        Assert.Equal(["captain"], burst.Classes);
        Assert.NotNull(pack.FindCreature("goblin"));
    }

    [Fact]
    public void HeroesArePlacedOnAnEmptyField()
    {
        this.table.Dm(new PutDocument(new Battle { Id = "prepared", Name = "Ambush" }));

        var battle = this.table.Battle(this.table.Dm(new StartBattle("prepared")).CreatedId!);

        Assert.All(battle.Combatants, c => Assert.NotNull(c.Cell));
        Assert.Equal(battle.Combatants.Count, battle.Combatants.Select(c => c.Cell).Distinct().Count());
    }

    [Fact]
    public void TheSurroundingsOfAPlaceShowWhatCanHappenThere()
    {
        this.PrepareTown();
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "fire", Kind = EntryKind.Event, Name = "The fire", ParentId = "inn" }));
        this.table.Dm(new PutDocument(new GameMap { Id = "yard", Name = "Yard", Markers = [new MapMarker { TargetId = "inn" }] }));
        this.table.Dm(new PutDocument(new Battle { Id = "brawl", Name = "Brawl", MapId = "yard" }));
        this.table.Dm(new PutDocument(new Battle { Id = "elsewhere", Name = "Elsewhere" }));

        var around = Surroundings.Of(this.table.State, "inn");

        Assert.Equal(["brawl"], around.Battles.Select(b => b.Id));
        Assert.Equal(["fire"], around.Happenings.Select(e => e.Id));
        Assert.Equal(["town", "keeper"], around.Others.Select(e => e.Id));
        Assert.Equal(["yard"], around.Maps.Select(m => m.Id));
    }

    [Fact]
    public void ABattleIsPartOfTheGraphOnlyWhileItIsPrepared()
    {
        this.PrepareTown();
        this.table.Dm(new PutDocument(new Battle { Id = "brawl", Name = "Brawl", Notes = "Starts in @[The Inn](inn)." }));

        Assert.Contains(CampaignGraph.Build(this.table.State).Nodes, n => n is { Id: "brawl", Kind: EntryKind.Battle });

        this.table.Dm(new PutDocument(this.table.Battle("brawl") with { Status = BattleStatus.Finished }));

        Assert.DoesNotContain(CampaignGraph.Build(this.table.State).Nodes, n => n.Id == "brawl");
    }

    private void PrepareTown()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "town", Kind = EntryKind.Location, Name = "Harrowmere" }));
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "inn", Kind = EntryKind.Location, Name = "The Inn", ParentId = "town", Snippets = [new Snippet { Text = "Here sleeps @[Anna](anna)." }] }));
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "keeper", Kind = EntryKind.Person, Name = "Mara", Relations = [new Relation { TargetId = "inn", Label = "owns" }] }));
    }
}
