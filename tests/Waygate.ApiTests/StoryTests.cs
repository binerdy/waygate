using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class StoryTests
{
    private readonly TestTable table = new();

    [Fact]
    public void WhatWasShownCanBeSeenAgainByThoseWhoSawIt()
    {
        this.table.Dm(new PutDocument(new Picture { Id = "letter", Name = "Pim's secret letter" }));
        this.table.Dm(new PutDocument(new Picture { Id = "plan", Name = "Plan" }));
        this.table.Dm(new PutDocument(new Picture { Id = "field", Name = "Field" }));
        this.table.Dm(new PutDocument(new GameMap { Id = "tower", Name = "Tower of the traitor", PictureId = "field" }));
        this.table.Dm(new ShowScene(SceneKind.Picture, "letter", "A letter", ["anna"]));
        this.table.Dm(new ShowScene(SceneKind.Map, "tower", string.Empty, []));
        this.table.Dm(new ShowScene(SceneKind.Nothing, null, string.Empty, []));

        var anna = new PlayerView(this.table.State, TestTable.AnnaMember);
        var ben = new PlayerView(this.table.State, TestTable.BenMember);

        Assert.True(anna.CanSeePicture("letter"));
        Assert.False(ben.CanSeePicture("letter"));
        Assert.True(anna.CanSeePicture("field") && ben.CanSeePicture("field"));
        Assert.False(anna.CanSeePicture("plan") || ben.CanSeePicture("plan"));
        Assert.DoesNotContain("tower", this.table.ViewOf(TestTable.AnnaMember).Keys);
        Assert.DoesNotContain("secret letter", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.DoesNotContain("traitor", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
    }

    [Fact]
    public void AMessageForOnePlayerSaysSoWithoutNamingAnybody()
    {
        this.table.Dm(new TellStory("Just you", ["anna"]));
        this.table.Dm(new TellStory("Two of you", ["anna", "ben"]));

        var seen = this.LogOf(TestTable.AnnaMember);

        Assert.False(seen.Single(l => l.Text == "Just you").IsForOthersToo);
        Assert.True(seen.Single(l => l.Text == "Two of you").IsForOthersToo);
        Assert.Equal(["anna"], seen.Single(l => l.Text == "Two of you").CharacterIds);
        Assert.DoesNotContain(this.LogOf(TestTable.BenMember), l => l.Text == "Just you");
    }

    [Fact]
    public void UnlockingEverythingIsToldOnce()
    {
        this.table.Dm(new PutDocument(Bell()));
        this.table.Dm(new SetUnlocks("bell", [Unlock.Name, "thirteen", "crack"], ["anna"]));

        Assert.Equal(["You now know @[The bell](bell)."], this.LogOf(TestTable.AnnaMember).Select(l => l.Text));
        Assert.Equal(2, ((CatalogEntry)this.table.ViewOf(TestTable.AnnaMember)["bell"]).Snippets.Count);
    }

    [Fact]
    public void AnEventWithoutAKnownNameIsCalledByWhatWasLearned()
    {
        this.table.Dm(new PutDocument(Bell()));
        this.table.Dm(new SetUnlocks("bell", ["thirteen"], ["anna"]));
        this.table.Dm(new SetUnlocks("bell", ["crack"], ["ben"]));

        Assert.Equal("Thirteen", ((CatalogEntry)this.table.ViewOf(TestTable.AnnaMember)["bell"]).Name);
        Assert.Equal(["Something new: @[Thirteen](bell)"], this.LogOf(TestTable.AnnaMember).Select(l => l.Text));
        Assert.Equal("… hid a crack in the …", ((CatalogEntry)this.table.ViewOf(TestTable.BenMember)["bell"]).Name);
        Assert.DoesNotContain("Mordecai", this.table.SentTo(TestTable.BenMember), StringComparison.Ordinal);
    }

    [Fact]
    public void OwnNotesCanMentionEachOther()
    {
        this.table.As(TestTable.AnnaMember, new SaveNote(new Note { Id = "corin", CharacterId = "anna", Title = "Corin", Text = "Sells rope." }));
        this.table.As(TestTable.AnnaMember, new SaveNote(new Note { Id = "theory", CharacterId = "anna", Title = "Theory", Text = "It was @[Corin](corin)." }));

        Assert.Equal("It was @[Corin](corin).", ((Note)this.table.ViewOf(TestTable.AnnaMember)["theory"]).Text);

        this.table.As(TestTable.AnnaMember, new SaveNote(new Note { Id = "theory", CharacterId = "anna", Title = "Theory", Text = "It was @[Corin](corin).", IsShared = true }));
        Assert.Equal("It was Corin.", ((Note)this.table.ViewOf(TestTable.BenMember)["theory"]).Text);
        Assert.DoesNotContain("corin", this.table.ViewOf(TestTable.BenMember).Keys);

        this.table.As(TestTable.AnnaMember, new RemoveNote("corin"));
        Assert.Equal("It was Corin.", this.table.State.Get<Note>("theory")!.Text);
    }

    [Fact]
    public void ANoteOfTheDungeonMasterIsNeverNamedToPlayers()
    {
        this.table.Dm(new SaveNote(new Note { Id = "plot", Title = "Mordecai did it" }));
        this.table.Dm(new TellStory("See @[Mordecai did it](plot).", []));

        Assert.Equal([$"See {ReferenceText.Unknown}."], this.LogOf(TestTable.AnnaMember).Select(l => l.Text));
    }

    [Fact]
    public void NotesJoinTheGraphOnlyWhenAskedForAndLinked()
    {
        this.table.Dm(new PutDocument(Bell()));
        this.table.Dm(new SaveNote(new Note { Id = "linked", Title = "Who rang?", Text = "@[The bell](bell)" }));
        this.table.Dm(new SaveNote(new Note { Id = "alone", Title = "Shopping" }));

        var graph = CampaignGraph.Build(this.table.State, withNotes: true);

        Assert.Contains(new GraphEdge("linked", "bell", string.Empty, true), graph.Edges);
        Assert.Contains(graph.Nodes, n => n is { Id: "linked", Kind: EntryKind.Note });
        Assert.DoesNotContain(graph.Nodes, n => n.Id == "alone");
        Assert.DoesNotContain(CampaignGraph.Build(this.table.State).Nodes, n => n.Kind == EntryKind.Note);
    }

    [Fact]
    public void TheDungeonMasterSeesHeroesTiedToWhatTheirNotesMention()
    {
        this.table.Dm(new PutDocument(Bell()));
        this.table.As(TestTable.AnnaMember, new SaveNote(new Note { Id = "anna-1", CharacterId = "anna", Title = "Who rang?", Text = "@[The bell](bell), and again @[The bell](bell)" }));
        this.table.Dm(new SaveNote(new Note { Id = "own", Title = "Plan", Text = "@[Ben](ben) finds it" }));

        var graph = CampaignGraph.Build(this.table.State);

        Assert.Equal([new GraphEdge("anna", "bell", CampaignGraph.NotesLabel, true)], graph.Edges.Where(e => e.FromId == "anna"));
        Assert.DoesNotContain(graph.Edges, e => e.ToId == "ben");
        Assert.Contains(new GraphEdge("anna", "anna-1", CampaignGraph.WroteLabel, true), CampaignGraph.Build(this.table.State, withNotes: true).Edges);
    }

    [Fact]
    public void TheDungeonMasterMayWriteWhatAPlayerMissed()
    {
        this.table.Dm(new PutDocument(Bell()));
        this.table.Dm(new SaveNote(new Note { Id = "missed", CharacterId = "anna", Title = "The bell", Text = "It rang thirteen times. @[The bell](bell)" }));

        var seen = Assert.IsType<Note>(this.table.ViewOf(TestTable.AnnaMember)["missed"]);
        Assert.True(seen.IsByDungeonMaster);
        Assert.DoesNotContain("The bell]", seen.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("missed", this.table.ViewOf(TestTable.BenMember).Keys);

        this.table.As(TestTable.AnnaMember, new SaveNote(seen with { Title = "Thirteen", IsByDungeonMaster = false }));
        var kept = this.table.State.Get<Note>("missed")!;
        Assert.True(kept.IsByDungeonMaster);
        Assert.Contains("@[The bell](bell)", kept.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ANoteThePlayerWroteStaysTheirsWhenTheDungeonMasterAddsToIt()
    {
        this.table.As(TestTable.AnnaMember, new SaveNote(new Note { Id = "mine", CharacterId = "anna", Title = "Debts", IsByDungeonMaster = true }));
        this.table.Dm(new SaveNote(this.table.State.Get<Note>("mine")! with { Text = "Ten gold to Ben" }));

        Assert.False(this.table.State.Get<Note>("mine")!.IsByDungeonMaster);
        Assert.Equal("Ten gold to Ben", this.table.State.Get<Note>("mine")!.Text);
    }

    [Fact]
    public void TheChronicleTellsAnEveningFromStartToEnd()
    {
        static LogEntry At(int day, int hour, LogKind kind, string text, string? picture = null) => new() { At = new DateTimeOffset(2026, 3, day, hour, 0, 0, TimeSpan.Zero), Kind = kind, Text = text, PictureId = picture, IsForEveryone = true };
        var state = CampaignState.From(
        [
            At(8, 1, LogKind.Story, "Past midnight"),
            At(7, 20, LogKind.Story, "It begins"),
            At(7, 21, LogKind.Discovery, "One"),
            At(7, 22, LogKind.Roll, "1d20"),
            At(7, 23, LogKind.Discovery, "Two"),
            At(14, 20, LogKind.Story, "Shown: A letter", "letter"),
            At(14, 21, LogKind.Battle, "A battle begins: Ambush. Roll initiative!"),
            At(14, 22, LogKind.Battle, "Goblin hits Anna."),
            At(14, 23, LogKind.Character, "Anna reaches level 2!"),
        ]);

        var evenings = Chronicle.Of(state, TimeZoneInfo.Utc);

        Assert.Equal([new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 7)], evenings.Select(e => e.Day));
        Assert.Equal([ChronicleKind.Shown, ChronicleKind.Battle, ChronicleKind.Milestone], evenings[0].Events.Select(e => e.Kind));
        Assert.Equal(["It begins", "One", "Past midnight"], evenings[1].Events.Select(e => e.First.Text));
        Assert.Equal(2, evenings[1].Count(ChronicleKind.Discovered));
        Assert.Equal(["Past midnight"], Assert.Single(Chronicle.Of(state, TimeZoneInfo.Utc, (e, _) => e.Text.Contains("midnight", StringComparison.Ordinal))).Events.Select(e => e.First.Text));
    }

    [Fact]
    public void TheLogOfARealBattleReachesTheChronicle()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new EndBattle(battle.Id));
        this.table.Dm(new GrantLevel(["anna"]));

        Assert.Equal([ChronicleKind.Battle, ChronicleKind.Battle, ChronicleKind.Milestone], Chronicle.Of(this.table.State, TimeZoneInfo.Utc).SelectMany(e => e.Events).Select(e => e.Kind));
    }

    [Theory]
    [InlineData("ROPE", true)]
    [InlineData("corin rope", true)]
    [InlineData("elan", true)]
    [InlineData("corin gold", false)]
    [InlineData("  ", true)]
    [InlineData("n1", false)]
    public void AStorySearchFindsEveryWordInAnyText(string query, bool isFound) =>
        Assert.Equal(isFound, new StorySearch(query).Matches("Élan", "@[Corin](n1) sells no rope."));

    [Fact]
    public void AnExcerptShowsTheWordsAroundTheHit()
    {
        var text = $"{string.Join(' ', Enumerable.Repeat("water", 40))} there is no rope here {string.Join(' ', Enumerable.Repeat("water", 40))}";

        var excerpt = new StorySearch("rope").Excerpt(text, 60)!;

        Assert.Contains("no rope here", excerpt, StringComparison.Ordinal);
        Assert.True(excerpt is ['…', .., '…'] && excerpt.Length <= 62);
        Assert.Null(new StorySearch("gold").Excerpt(text));
    }

    [Fact]
    public void PicturesAreSortedByWhatUsesThem()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Kind = EntryKind.Creature, Name = "Ink", PictureIds = ["ink"] }));
        this.table.Dm(new PutDocument(new CatalogEntry { Kind = EntryKind.Handout, Name = "Letter", PictureIds = ["letter"] }));
        this.table.Dm(new PutDocument(new GameMap { Name = "Tower", PictureId = "tower" }));
        this.table.Dm(new PutDocument(this.table.State.Get<Character>("anna")! with { PortraitId = "face" }));

        var uses = new PictureUses(this.table.State);

        Assert.True(uses.IsUsedAs("ink", PictureUse.Figure) && uses.IsUsedAs("face", PictureUse.Figure));
        Assert.True(uses.IsUsedAs("letter", PictureUse.Handout) && !uses.IsUsedAs("letter", PictureUse.Other));
        Assert.True(uses.IsUsedAs("tower", PictureUse.Map) && uses.IsUsedAs("unused", PictureUse.Other));
        Assert.Equal(["Ink"], uses.NamesOf("ink"));
    }

    private static CatalogEntry Bell() => new()
    {
        Id = "bell",
        Kind = EntryKind.Event,
        Name = "The bell",
        Snippets = [new Snippet { Id = "thirteen", Title = "Thirteen", Text = "It strikes thirteen." }, new Snippet { Id = "crack", Text = "@[Mordecai](spy) hid a crack in the bell metal." }],
    };

    private List<LogEntry> LogOf(string memberId) => [.. this.table.ViewOf(memberId).Values.OfType<LogEntry>().OrderBy(l => l.At)];
}
