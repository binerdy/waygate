using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Hosting;

namespace Waygate.ApiTests;

public sealed class PlayerAssistantTests : IAsyncDisposable
{
    private readonly TestTable table = new(Pack());
    private readonly SuggestionBox box = new();
    private readonly SeatedPlayer anna;
    private readonly CampaignTools tools;

    public PlayerAssistantTests()
    {
        this.anna = new SeatedPlayer(this.table, TestTable.AnnaMember);
        this.tools = new CampaignTools(this.anna, this.box);
    }

    private Character Hero => this.table.State.Get<Character>("anna")!;

    public ValueTask DisposeAsync() => this.anna.DisposeAsync();

    [Fact]
    public async Task ANewHeroIsWrittenWithinTheLimitsOfTheLevel()
    {
        this.table.Dm(new PutDocument(new Character { Id = "anna", MemberId = TestTable.AnnaMember }));

        var answer = await this.UseAsync("propose_hero", new
        {
            changes = new
            {
                name = "Anna",
                species = "human",
                @class = "Bard",
                skills = List("Athletics", "perception", "Stealth"),
                spells = List("Hum", "Song", "Storm"),
                feats = List("Grappler"),
                scores = new { strength = 8, dexterity = 14, constitution = 13, intelligence = 10, wisdom = 12, charisma = 15 },
                belongings = new object[] { new { name = "sword" }, new { name = "Lute", quantity = 2 } },
                weaknesses = List("Cannot stay silent."),
            },
            reason = "A singer.",
        });

        Assert.Equal(string.Empty, this.Hero.Name);
        Assert.Contains("\"Stealth\" is no skill to choose", answer, StringComparison.Ordinal);
        Assert.Contains("\"Storm\" is no spell this hero can learn", answer, StringComparison.Ordinal);
        Assert.Contains("1 feats are too many; 0 are allowed", answer, StringComparison.Ordinal);
        Assert.Contains("\"Lute\" is not in the rule book", answer, StringComparison.Ordinal);
        Assert.Contains("- The background story is empty.", answer, StringComparison.Ordinal);

        await this.AcceptAsync();

        Assert.Equal(("Anna", "human", "bard", 15), (this.Hero.Name, this.Hero.SpeciesId, this.Hero.ClassId, this.Hero.BaseAbilities.Charisma));
        Assert.Equal(["athletics", "perception"], this.Hero.SkillIds);
        Assert.Equal(["hum", "song"], this.Hero.SpellIds);
        Assert.Empty(this.Hero.FeatIds);
        Assert.Equal([("sword", 1, true), (null, 2, false)], this.Hero.Inventory.Select(i => (i.ItemId, i.Quantity, i.IsEquipped)));
        Assert.Empty(this.box.Open);
    }

    [Fact]
    public async Task ASecondSuggestionAddsToTheOneThatWaitsAndKeepsWhatThePlayerTyped()
    {
        this.table.Dm(new PutDocument(this.Hero with { Status = CharacterStatus.Draft }));
        await this.UseAsync("propose_hero", new { changes = new { backstory = "Born at sea." } });
        await this.UseAsync("propose_hero", new { changes = new { personality = "Loud." } });
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.Hero with { Appearance = "Red hair." }));

        Assert.Equal(["Personality", "Background story"], Assert.Single(this.box.Open).Changes.Select(c => c.Field).OrderDescending());
        await this.AcceptAsync();

        Assert.Equal(("Born at sea.", "Loud.", "Red hair."), (this.Hero.Backstory, this.Hero.Personality, this.Hero.Appearance));
    }

    [Fact]
    public async Task CommentsOfTheDungeonMasterAreSettledAndSent()
    {
        this.table.Dm(new PutDocument(this.Hero with { Status = CharacterStatus.Submitted }));
        this.table.Dm(new ReviewCharacter("anna", false, [new ReviewComment { Id = "why", Topic = "Story", Text = "Why did she leave home?" }]));

        var read = await this.UseAsync("read_my_hero");
        var unknown = await this.UseAsync("propose_hero", new { changes = new { replies = new[] { new { commentId = "other", reply = "Hm" } } } });
        await this.UseAsync("propose_hero", new { changes = new { backstory = "She fled a wedding.", replies = new[] { new { commentId = "why", reply = "See the story." } } }, sendForReview = true });

        Assert.Contains("- [why] (Story) Why did she leave home? | OPEN", read, StringComparison.Ordinal);
        Assert.StartsWith("Nothing was proposed", unknown, StringComparison.Ordinal);
        Assert.Equal(CharacterStatus.ChangesRequested, this.Hero.Status);
        await this.AcceptAsync();

        var comment = Assert.Single(this.Hero.Comments);
        Assert.Equal((CharacterStatus.Submitted, "She fled a wedding.", "See the story.", true), (this.Hero.Status, this.Hero.Backstory, comment.Reply, comment.IsResolved));
    }

    [Theory]
    [InlineData(false, CharacterStatus.Draft)]
    [InlineData(true, CharacterStatus.Submitted)]
    public async Task AHeroInPlayStaysUntilTheDungeonMasterAgrees(bool sends, CharacterStatus expected)
    {
        await this.UseAsync("propose_hero", new { changes = new { skills = List("Perception") }, sendForReview = sends });
        await this.AcceptAsync();

        var change = Assert.Single(this.table.State.All<HeroChange>());
        Assert.Empty(this.Hero.SkillIds);
        Assert.Equal((expected, "perception"), (change.Status, Assert.Single(change.Edited.SkillIds)));
    }

    [Fact]
    public async Task ALevelUpLeavesTheOriginAlone()
    {
        this.table.Dm(new PutDocument(this.Hero with { Level = 3, HitPointRolls = [6, 6] }));
        this.table.Dm(new GrantLevel(["anna"]));

        var answer = await this.UseAsync("propose_hero", new { changes = new { @class = "Mage", improvements = List("Strength", "Strength", "Strength") } });
        await this.AcceptAsync();

        Assert.Contains("species, class, background and scores stay", answer, StringComparison.Ordinal);
        Assert.Equal("fighter", this.Hero.ClassId);
        Assert.Equal([Ability.Strength, Ability.Strength], this.Hero.Improvements);
    }

    [Fact]
    public async Task ATurnIsPreparedAndForgottenOnceItIsOver()
    {
        var battle = this.table.StartBattle();

        var turn = await this.UseAsync("read_my_turn");
        var far = await this.UseAsync("propose_move", new { x = 11, y = 11 });
        await this.UseAsync("propose_action", new { action = "Sword", targets = List("Goblin"), reason = "It is close." });
        await this.UseAsync("propose_battle_step", new { step = "EndTurn" });

        Assert.Contains("turn of this hero", turn, StringComparison.Ordinal);
        Assert.Contains("- Goblin (id: goblin, Foes) at x 2, y 1, 5 ft. away, Unhurt", turn, StringComparison.Ordinal);
        Assert.StartsWith("Nothing was proposed", far, StringComparison.Ordinal);
        Assert.Equal(2, this.box.Open.Count);
        this.table.Dice.Then(15, 6);
        await this.AcceptAsync();
        Assert.True(this.table.Battle(battle.Id).Find("goblin")!.HitPoints < 7);

        this.table.As(TestTable.AnnaMember, new EndTurn(battle.Id));
        this.box.Tidy(this.anna.State);
        Assert.Empty(this.box.Open);
        Assert.StartsWith("Nothing was proposed", await this.UseAsync("propose_action", new { action = "Sword", targets = List("Goblin") }), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingOfOthersIsReadOrTouched()
    {
        this.table.Dm(new PutDocument(this.table.State.Get<Character>("ben")! with { Weaknesses = ["vain"] }));
        this.table.As(TestTable.BenMember, new SaveNote(new Note { Id = "secret", CharacterId = "ben", Text = "I took the ring." }));
        this.table.As(TestTable.BenMember, new SaveNote(new Note { Id = "shared", CharacterId = "ben", Text = "The mill burns.", IsShared = true }));

        var notes = await this.UseAsync("read_notes");
        var hero = await this.UseAsync("propose_hero", new { changes = new { gold = 5 }, hero = "Ben" });
        var note = await this.UseAsync("propose_note", new { noteId = "shared", text = "Mine now." });

        Assert.Contains("The mill burns.", notes, StringComparison.Ordinal);
        Assert.DoesNotContain("ring", notes, StringComparison.Ordinal);
        Assert.Contains("not a character of this player", hero, StringComparison.Ordinal);
        Assert.Contains("belongs to somebody else", note, StringComparison.Ordinal);
        Assert.Empty(this.box.Open);
        Assert.Empty(this.anna.Sent);
    }

    [Fact]
    public async Task EverythingAPlayerMayDoCanBeSuggested()
    {
        var suggested = new HashSet<Type>();
        this.box.Changed += (_, _) => suggested.UnionWith(this.box.Open.SelectMany(s => s.Commands(this.anna)).Select(c => c.GetType()));

        await this.DoAsync("propose_look", new { dice = "Moonstone", picture = "hero" });
        await this.DoAsync("propose_note", new { title = "Clue", text = "Ask @Ben." });
        await this.DoAsync("propose_note", new { noteId = this.table.State.All<Note>().Single().Id, isDeleted = true });
        await this.DoAsync("propose_roll", new { dice = "2d6", label = "Luck" });
        await this.DoAsync("propose_values", new { hitPoints = 5, conditions = List("poisoned"), resource = "Action Surge", resourceUsed = 1 });
        await this.DoAsync("propose_hand_over", new { item = "Sword", to = "Ben" });
        await this.DoAsync("propose_hero", new { changes = new { gold = 7 } });
        await this.DoAsync("propose_hero_step", new { step = "DiscardChanges" });
        this.table.Dm(new PutDocument(this.Hero with { Inventory = [new InventoryItem { ItemId = "draught", Name = "Draught" }] }));
        await this.DoAsync("propose_action", new { action = "Drink" });
        await this.CheckAsync(new Check { Id = "climb", Kind = CheckKind.Skill, SkillId = "athletics", CharacterIds = ["anna"], TargetNumber = 30, AllowsIdeas = true }, "SuggestIdea", "Roll", "KeepResult");
        await this.FightAsync();
        await this.CreateAsync();

        Assert.Equal([], TableService.PlayerCommands.Except(suggested).Select(t => t.Name));
        Assert.Equal([], suggested.Except(TableService.PlayerCommands).Select(t => t.Name));
    }

    [Fact]
    public async Task TheModelCanAnswerWithYesAndNo()
    {
        using var service = new ScriptedAiService();
        service.Calls("propose_note", new { title = "True", text = "A debt.", isShared = true }).Says("Done.");
        var assistant = new CampaignAssistant(this.anna, new AiSettings { Endpoint = "http://ai.test/v1", ChatModel = "chat" }, service.Client(), this.box);

        await assistant.AskAsync("Write it down").ToListAsync();

        Assert.True(Assert.Single(this.box.Open) is { IsShared: true, Title: "True" });
    }

    [Fact]
    public async Task OtherAiAppsHelpPlayersAsWell()
    {
        await using var hosted = await HostedTable.StartAsync();
        var player = await hosted.JoinAsync("Anna", "anna");
        await using var first = await McpHost.StartAsync(player, this.box, 0);
        await using var second = await McpHost.StartAsync(player, this.box, first.Address.Port);
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = second.Address, AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {first.Token}" } }));

        var answer = await client.CallToolAsync("propose_note", new Dictionary<string, object?> { ["text"] = "Ask @Ben." });

        Assert.NotEqual(first.Address.Port, second.Address.Port);
        Assert.NotEqual(true, answer.IsError);
        Assert.StartsWith("Proposed.", Assert.IsType<TextContentBlock>(Assert.Single(answer.Content)).Text, StringComparison.Ordinal);
        Assert.Equal(new CampaignTools(player, this.box).Functions.Select(f => f.Name).Order(), (await client.ListToolsAsync()).Select(t => t.Name).Order());
        Assert.Null((await this.box.AcceptAsync(player, this.box.Open[0].Id)).Error);
        await HostedTable.WaitAsync(() => hosted.Session.State.All<Note>().Any(n => n.Text == "Ask @[Ben](ben)."), "the note");
    }

    private static T[] List<T>(params T[] values) => values;

    private static RulePack Pack()
    {
        var pack = TestPack.Create();
        return pack with
        {
            Skills = [.. pack.Skills, new Skill("stealth", "Stealth", Ability.Dexterity)],
            Feats = [new Feat { Id = "grappler", Name = "Grappler" }],
            Items = [.. pack.Items, new Item { Id = "draught", Name = "Draught", Action = new ActionDefinition { Id = "drink", Name = "Drink", Healing = "1d4", IsSelfOnly = true, UsesUpItem = true } }],
            Classes =
            [
                .. pack.Classes,
                new ClassDefinition { Id = "bard", Name = "Bard", SkillChoices = ["athletics", "perception"], SpellAbility = Ability.Charisma, SpellSlots = [[2]], CantripsKnown = [1], SpellsKnown = [2] },
            ],
            Spells = [.. pack.Spells, Song("hum", "Hum", 0), Song("song", "Song", 1), Song("storm", "Storm", 3)],
        };

        static Spell Song(string id, string name, int level) => new() { Id = id, Name = name, Level = level, Classes = ["bard"], Action = new ActionDefinition { Id = id, Name = name } };
    }

    private Task<string> UseAsync(string tool, object? arguments = null) => AiCampaign.UseAsync(this.tools, tool, arguments);

    private async Task AcceptAsync() => Assert.Null((await this.box.AcceptAsync(this.anna, this.box.Open[0].Id)).Error);

    private async Task DoAsync(string tool, object arguments)
    {
        Assert.StartsWith("Proposed.", await this.UseAsync(tool, arguments), StringComparison.Ordinal);
        await this.AcceptAsync();
    }

    private async Task CheckAsync(Check check, params string[] steps)
    {
        this.table.Dm(new CallCheck(check));
        foreach (var step in steps.Except(["KeepResult"]))
        {
            await this.DoAsync("propose_check", new { step, idea = "I use a rope." });
        }

        this.table.Dm(new PutDocument(this.table.State.Get<Check>(check.Id)! with { IsOpen = true, Results = [.. this.table.State.Get<Check>(check.Id)!.Results.Select(r => r with { IsUndecided = true })] }));
        await this.DoAsync("propose_check", new { step = "KeepResult" });
    }

    private async Task FightAsync()
    {
        this.table.Dm(new PutDocument(new Battle { Id = "early", Name = "Ambush", Combatants = [CombatantFactory.From(this.table.Engine.Pack.FindCreature("goblin")!) with { Id = "goblin", Cell = new Cell(2, 1) }] }));
        var id = this.table.Dm(new StartBattle("early")).CreatedId!;
        await this.DoAsync("propose_battle_step", new { step = "RollInitiative" });
        this.table.Dm(new ChangeCombatant(id, "hero-anna") { Initiative = 30 });
        this.table.Dm(new RollInitiative(id));
        this.table.Dm(new MoveCombatant(id, "hero-anna", new Cell(1, 1), true));
        this.table.Dm(new BeginRounds(id));
        await this.DoAsync("propose_action", new { action = "basic-dodge" });
        await this.DoAsync("propose_move", new { x = 1, y = 2 });
        var pending = new PendingReaction { ReactorId = "hero-anna", SourceId = "goblin" };
        this.table.Dm(new PutDocument(this.table.Battle(id) with { Pending = [pending] }));
        await this.DoAsync("propose_reaction", new { });
        await this.DoAsync("propose_battle_step", new { step = "EndTurn" });
        this.table.Dm(new ChangeCombatant(id, "hero-anna") { HitPoints = 0 });
        while (this.table.Battle(id).CurrentId != "hero-anna")
        {
            this.table.Dm(new EndTurn(id));
        }

        await this.DoAsync("propose_battle_step", new { step = "RollDeathSave" });
        this.table.Dm(new EndBattle(id));
    }

    private async Task CreateAsync()
    {
        this.table.Dm(new PutDocument(new Character { Id = "anna", MemberId = TestTable.AnnaMember, Name = "Anna", Level = 2, SpeciesId = "human", ClassId = "fighter" }));
        await this.DoAsync("propose_hero", new { changes = new { gold = 3 } });
        await this.DoAsync("propose_hero_step", new { step = "RollScores" });
        await this.DoAsync("propose_hero_step", new { step = "RollHitPoints" });
        await this.DoAsync("propose_hero_step", new { step = "LeaveCharacter" });
        await this.DoAsync("propose_hero_step", new { step = "ChooseCharacter", hero = "Anna" });
        await this.DoAsync("propose_hero_step", new { step = "SendForReview" });
    }
}
