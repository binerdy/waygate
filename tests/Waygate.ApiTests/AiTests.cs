using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.ApiTests;

public sealed class AiTests
{
    private static readonly string[] ReadingTools = ["search_catalog", "read_entry", "list_connections", "list_heroes", "read_recent_log", "list_battles", "search_rules", "read_notes"];

    [Fact]
    public async Task ReadingAnEntryShowsBothDirections()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var tools = new CampaignTools(campaign.Session);

        var spy = await AiCampaign.UseAsync(tools, "read_entry", new { entry = "mordecai" });
        var crew = await AiCampaign.UseAsync(tools, "read_entry", new { entry = "crew" });

        Assert.Contains("double agent", spy, StringComparison.Ordinal);
        Assert.Contains("The hooded stranger", spy, StringComparison.Ordinal);
        Assert.Contains("(hidden from all players)", spy, StringComparison.Ordinal);
        Assert.Contains("-> betrays -> Red Tide", spy, StringComparison.Ordinal);
        Assert.Contains("-> is part of -> Greyharbor", spy, StringComparison.Ordinal);
        Assert.Contains("Mentions:\n- Mordecai (id: spy, Person) mentions Greyharbor", spy, StringComparison.Ordinal);
        Assert.Contains("Mentioned by:\n- Red Tide", spy, StringComparison.Ordinal);
        Assert.Contains("- Mordecai (id: spy, Person) -> betrays", crew, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectionsAreFollowedAsFarAsAsked()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        await campaign.Session.SendAsync(new PutDocument(new CatalogEntry { Id = "owner", Name = "Old Nell", Relations = [new Relation { TargetId = "harbor", Label = "owns" }] }));
        var tools = new CampaignTools(campaign.Session);

        var near = await AiCampaign.UseAsync(tools, "list_connections", new { entry = "owner", depth = 1 });
        var far = await AiCampaign.UseAsync(tools, "list_connections", new { entry = "owner", depth = 99 });

        Assert.DoesNotContain("Mordecai", near, StringComparison.Ordinal);
        Assert.Contains("betrays", far, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("search_catalog", """{"query":"smuggler"}""", "Mordecai (id: spy")]
    [InlineData("search_catalog", """{"kind":"location"}""", "1 found:\n- Greyharbor")]
    [InlineData("search_catalog", """{"query":"dragon"}""", "Nothing found")]
    [InlineData("read_entry", """{"entry":"Nobody"}""", "no entry")]
    [InlineData("list_heroes", "{}", "Weaknesses: afraid of the dark")]
    [InlineData("list_heroes", "{}", "level 1: 1/2")]
    [InlineData("list_heroes", "{}", "Sword (equipped)")]
    [InlineData("list_heroes", "{}", "Conditions: poisoned")]
    [InlineData("read_recent_log", """{"count":5}""", "The ship lands.")]
    [InlineData("list_battles", "{}", "Goblin (Foes): HP 7/7, AC 13, hidden from players")]
    [InlineData("search_rules", """{"query":"goblin"}""", "Creature: Goblin")]
    [InlineData("search_rules", """{"query":"action surge extra attack"}""", "Feature: Extra Attack (Fighter, level 5)")]
    public async Task ToolsFindWhatTheTableKnows(string tool, string arguments, string expected)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var values = JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)!;

        var result = await new CampaignTools(campaign.Session).Functions.Single(f => f.Name == tool).InvokeAsync(new AIFunctionArguments(values, StringComparer.Ordinal));

        Assert.Contains(expected, Assert.IsType<string>(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProposalLeavesTheCatalogUnchanged()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var before = campaign.Session.State.All<CatalogEntry>().ToHashSet();
        var tools = new CampaignTools(campaign.Session);

        var result = await AiCampaign.UseAsync(tools, "propose_entry", new
        {
            kind = "person",
            name = "Captain Vane",
            reason = "The crew needs a face.",
            snippets = new[] { new { title = "Goal", text = "Wants @Mordecai dead." } },
            relations = new[] { new { target = "red tide", label = "leads" }, new { target = "Atlantis", label = "seeks" } },
            tags = "pirate Pirate".Split(' '),
            parent = "Greyharbor",
        });

        var proposal = Assert.Single(campaign.Session.State.All<Proposal>());
        Assert.True(before.SetEquals(campaign.Session.State.All<CatalogEntry>()));
        Assert.Equal((EntryKind.Person, "Captain Vane", "harbor"), (proposal.Entry.Kind, proposal.Entry.Name, proposal.Entry.ParentId));
        Assert.Equal("Wants @[Mordecai](spy) dead.", Assert.Single(proposal.Entry.Snippets).Text);
        Assert.Equal(("crew", "leads"), (Assert.Single(proposal.Entry.Relations).TargetId, proposal.Entry.Relations[0].Label));
        Assert.Single(proposal.Entry.Tags);
        Assert.Contains("\"Atlantis\" is not in the campaign", result, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProposedBattleIsScaledPlacedAndWaits()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var tools = new CampaignTools(campaign.Session);

        var result = await AiCampaign.UseAsync(tools, "propose_battle", new { name = "Ambush", opponents = new[] { new { name = "goblin", count = 2 }, new { name = "Balrog", count = 1 } }, difficulty = "moderate", map = "Nowhere" });
        var nobody = await AiCampaign.UseAsync(tools, "propose_battle", new { name = "Nothing", opponents = new[] { new { name = "Balrog", count = 1 } } });

        var battle = Assert.Single(campaign.Session.State.All<BattleProposal>()).Battle;
        Assert.DoesNotContain(campaign.Session.State.All<Battle>(), b => b.Name == "Ambush");
        Assert.Equal(["Goblin 1", "Goblin 2"], battle.Combatants.Select(c => c.Name));
        Assert.All(battle.Combatants, c => Assert.NotNull(c.Cell));
        Assert.Contains("\"Balrog\" is neither", result, StringComparison.Ordinal);
        Assert.Contains("no map \"Nowhere\"", result, StringComparison.Ordinal);
        Assert.StartsWith("Nothing was proposed", nobody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProposedChangesKeepWhatIsThere()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var tools = new CampaignTools(campaign.Session);

        await AiCampaign.UseAsync(tools, "propose_changes", new { id = "spy", reason = "More depth", snippets = new[] { new { text = "Limps." } } });
        var empty = await AiCampaign.UseAsync(tools, "propose_changes", new { id = "spy", reason = "Nothing" });
        var duplicate = await AiCampaign.UseAsync(tools, "propose_entry", new { kind = "Person", name = "mordecai", reason = "Again" });

        var proposal = Assert.Single(campaign.Session.State.All<Proposal>());
        Assert.Equal("spy", proposal.Entry.Id);
        Assert.Equal(["clue", "truth"], proposal.Entry.Snippets.Take(2).Select(s => s.Id));
        Assert.Equal("Limps.", proposal.Entry.Snippets[2].Text);
        Assert.Equal(2, campaign.Session.State.Get<CatalogEntry>("spy")!.Snippets.Count);
        Assert.StartsWith("Nothing was proposed", empty, StringComparison.Ordinal);
        Assert.Contains("already exists", duplicate, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("@Red Tide's ship", "@[Red Tide](crew)'s ship")]
    [InlineData("ask @mordecai, now", "ask @[Mordecai](spy), now")]
    [InlineData("@The hooded stranger waits", "@[The hooded stranger](spy) waits")]
    [InlineData("@Anna", "@[Anna](anna)")]
    [InlineData("@Annabel", "@Annabel")]
    [InlineData("mail@Mordecai", "mail@Mordecai")]
    [InlineData("@Twin", "@Twin")]
    [InlineData("@[Mordecai](spy)", "@[Mordecai](spy)")]
    [InlineData("@[Mordecai](invented)", "@[Mordecai](spy)")]
    [InlineData("@[Nobody](invented)", "Nobody")]
    [InlineData("ask @[Mordecai]", "ask @[Mordecai](spy)")]
    public async Task MentionsBecomeReferencesWhenTheNameIsUnique(string written, string expected)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        await campaign.Session.SendAsync(new PutDocument(new CatalogEntry { Id = "twin1", Name = "Twin" }));
        await campaign.Session.SendAsync(new PutDocument(new CatalogEntry { Id = "twin2", Name = "Twin" }));

        await AiCampaign.UseAsync(new CampaignTools(campaign.Session), "propose_changes", new { id = "harbor", reason = "Test", snippets = new[] { new { text = written } } });

        Assert.Equal(expected, campaign.Session.State.All<Proposal>().Single().Entry.Snippets[1].Text);
    }

    [Fact]
    public async Task PlayersGetReadingToolsAndOnlyWhatTheyKnow()
    {
        await using var table = await HostedTable.StartAsync();
        await AiCampaign.FillAsync(table.Session);
        await table.Session.SendAsync(new PutDocument(table.Session.State.Get<Character>("ben")! with { Weaknesses = ["vain"], HitPoints = 3 }));
        var anna = await table.JoinAsync("Anna", "anna");
        await table.Session.SendAsync(new SetUnlocks("spy", ["clue"], ["anna"]));
        await HostedTable.WaitAsync(() => anna.State.Get<CatalogEntry>("spy") is not null, "the clue");
        var tools = new CampaignTools(anna);

        var spy = await AiCampaign.UseAsync(tools, "read_entry", new { entry = "spy" });
        var everything = string.Join('\n', spy, await AiCampaign.UseAsync(tools, "search_catalog"), await AiCampaign.UseAsync(tools, "list_battles"), await AiCampaign.UseAsync(tools, "read_recent_log"));
        var heroes = await AiCampaign.UseAsync(tools, "list_heroes");

        Assert.Equal(ReadingTools, tools.Functions.Select(f => f.Name));
        Assert.Contains("The crow rises", spy, StringComparison.Ordinal);
        Assert.DoesNotContain("double agent", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Mordecai", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Greyharbor", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Reinforcements", everything, StringComparison.Ordinal);
        Assert.Contains("HP 12/", heroes, StringComparison.Ordinal);
        Assert.Contains("Ben", heroes, StringComparison.Ordinal);
        Assert.Equal(2, heroes.Split("HP ").Length);
        Assert.DoesNotContain("vain", heroes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAssistantUsesToolsUntilItCanAnswer()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service
            .Calls("read_entry", new { entry = "Mordecai" })
            .Calls("propose_entry", new { kind = "Item", name = "Crow Ring", reason = "A clue", alias = (string?)null, snippets = new[] { new { title = "Look", text = "Belongs to @Mordecai." } }, relations = new[] { new { target = "spy", label = "owned by" } } })
            .Says("I suggest ", "a ring.")
            .Says("Gladly.");
        var assistant = campaign.Assistant();

        var events = await assistant.AskAsync("Invent a clue.").ToListAsync();
        var second = await assistant.AskAsync("Thanks!").ToListAsync();

        var proposal = Assert.Single(campaign.Session.State.All<Proposal>());
        Assert.Equal("Belongs to @[Mordecai](spy).", Assert.Single(proposal.Entry.Snippets).Text);
        Assert.Equal("spy", Assert.Single(proposal.Entry.Relations).TargetId);
        Assert.Collection(
            events,
            e => Assert.Equal(new ToolUsed("read_entry", "Mordecai (id: spy, Person)"), e),
            e => Assert.Equal("propose_entry", Assert.IsType<ToolUsed>(e).Name),
            e => Assert.Equal(new ProposalCreated(proposal.Id), e),
            e => Assert.Equal(new TextDelta("I suggest "), e),
            e => Assert.Equal(new TextDelta("a ring."), e),
            e => Assert.IsType<Completed>(e));
        Assert.IsType<Completed>(second[^1]);
        Assert.All(campaign.Service.Requests, r => Assert.Equal(("http://ai.test/v1/chat/completions", $"Bearer {AiCampaign.Key}"), (r.Address.ToString(), r.Authorization)));
        Assert.Contains("\"name\":\"propose_changes\"", campaign.Service.Requests[0].Body, StringComparison.Ordinal);
        Assert.Contains("double agent", campaign.Service.Requests[1].Body, StringComparison.Ordinal);
        Assert.Contains("Invent a clue.", campaign.Service.Requests[3].Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""["Limps.", "Is watched."]""")]
    [InlineData("""[{"text":"Limps."},{"text":"Is watched."}]""")]
    [InlineData("""["{\"text\":\"Limps.\"}","Is watched."]""")]
    [InlineData("""{"text":"Limps."}""", 1)]
    [InlineData("Limps.", 1)]
    public async Task ListsFromSmallModelsAreUnderstood(string snippets, int count = 2)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Calls("propose_entry", new { kind = "Person", name = "Silas", snippets, tags = "innkeeper" }).Says("Done.");

        await campaign.Assistant().AskAsync("Invent an innkeeper.").ToListAsync();

        var entry = Assert.Single(campaign.Session.State.All<Proposal>()).Entry;
        Assert.Equal(count == 1 ? "Limps." : "Limps. Is watched.", string.Join(' ', entry.Snippets.Select(s => s.Text)));
        Assert.Equal(["innkeeper"], entry.Tags);
    }

    [Theory]
    [InlineData("""propose_entry{kind:<|"|>Person<|"|>,name:<|"|>Silas "The Quill"<|"|>,snippets:[<|"|>Limps, a {little}.<|"|>,{text:<|"|>Is watched.<|"|>}],tags:[<|"|>Local<|"|>]}<tool_call|>""")]
    [InlineData("""<|tool_call>call:propose_entry{"kind":"Person","name":"Silas \"The Quill\"","snippets":["Limps, a {little}.","Is watched."],"tags":["Local"]}""")]
    [InlineData("""propose_entry(kind="Person", name='Silas "The Quill"', snippets=["Limps, a {little}.", "Is watched."], tags=["Local"])""")]
    public async Task ACallWrittenIntoTheAnswerIsCarriedOut(string call)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Says(["I propose Silas. ", .. call.Chunk(5).Select(c => new string(c))]).Says("Done.");

        var events = await campaign.Assistant().AskAsync("Invent an innkeeper.").ToListAsync();

        var entry = Assert.Single(campaign.Session.State.All<Proposal>()).Entry;
        Assert.Equal(("Silas \"The Quill\"", EntryKind.Person), (entry.Name, entry.Kind));
        Assert.Equal(["Limps, a {little}.", "Is watched."], entry.Snippets.Select(s => s.Text));
        Assert.Equal("I propose Silas. \n\nDone.", string.Concat(events.OfType<TextDelta>().Select(t => t.Text)));
    }

    [Fact]
    public async Task NothingMoreToSayAfterASuggestionIsNoError()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Calls("propose_entry", new { kind = "Person", name = "Silas" }).Says(string.Empty).Says("Gladly.");
        var assistant = campaign.Assistant();

        var events = await assistant.AskAsync("Invent an innkeeper.").ToListAsync();
        var next = await assistant.AskAsync("Thanks!").ToListAsync();

        Assert.IsType<Completed>(events[^1]);
        Assert.IsType<Completed>(next[^1]);
    }

    [Fact]
    public async Task SeveralWrittenCallsAndTheTextBetweenThemAreKept()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Says("First: propose_entry{kind:Person,name:Silas}\npropose_entry(kind=\"Location\", name='The Smuggler's Flagon')\nBoth wait for you.").Says("Done.");

        var events = await campaign.Assistant().AskAsync("Invent an innkeeper.").ToListAsync();

        Assert.Equal(["Silas", "The Smuggler's Flagon"], campaign.Session.State.All<Proposal>().Select(p => p.Entry.Name).Order());
        Assert.Equal("First: Both wait for you.\n\nDone.", string.Concat(events.OfType<TextDelta>().Select(t => t.Text)));
    }

    [Theory]
    [InlineData("Use propose_entry{name", "")]
    [InlineData("Use propose_", "changes with care")]
    [InlineData("Use propose_entry{", "[}")]
    public async Task TextThatOnlyLooksLikeACallStaysText(string first, string second)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Says(first, second);

        var events = await campaign.Assistant().AskAsync("How do you work?").ToListAsync();

        Assert.IsType<Completed>(events[^1]);
        Assert.Equal(first + second, string.Concat(events.OfType<TextDelta>().Select(t => t.Text)));
    }

    [Fact]
    public async Task WrongToolCallsAreReportedToTheModel()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Calls("delete_everything", new { }).Calls("read_entry", new { }).Says("Sorry.");

        var events = await campaign.Assistant().AskAsync("Hello").ToListAsync();

        Assert.Equal("There is no tool called delete_everything.", Assert.IsType<ToolUsed>(events[0]).Summary);
        Assert.StartsWith("The call failed", Assert.IsType<ToolUsed>(events[1]).Summary, StringComparison.Ordinal);
        Assert.IsType<Completed>(events[^1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Incorrect API key provided: secret-key-4711", "refused the API key")]
    [InlineData(HttpStatusCode.BadRequest, "Key secret-key-4711 or sk-abcdef123456 has no tools", "has no tools")]
    [InlineData(HttpStatusCode.BadRequest, "AIzaabcdef123456 is not valid", "is not valid", true)]
    [InlineData(HttpStatusCode.NotFound, "model 'chat' not found", "model 'chat' not found")]
    public async Task ErrorsAreReadableAndNeverShowTheKey(HttpStatusCode status, string message, string expected, bool isList = false)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var error = JsonSerializer.Serialize(new { error = new { message } });
        var body = isList ? $"[{error}]" : error;
        campaign.Service.Answers(body, status).Answers(body, status).Answers(body, status).Says("Now it works.");
        var assistant = campaign.Assistant();

        var failed = Assert.IsType<Failed>(Assert.Single(await assistant.AskAsync("First question").ToListAsync()));
        var draft = await Assert.ThrowsAsync<RuleException>(() => assistant.DraftBackstoryAsync(campaign.Session.State.Get<Character>("anna")!));
        var list = await Assert.ThrowsAsync<RuleException>(() => new ModelCatalog(campaign.Service.Client()).ListAsync(campaign.Settings));
        var recovered = await assistant.AskAsync("Second question").ToListAsync();

        Assert.All([failed.Message, draft.Message, list.Message], m =>
        {
            Assert.Contains(expected, m, StringComparison.Ordinal);
            Assert.DoesNotContain("4711", m, StringComparison.Ordinal);
            Assert.DoesNotContain("abcdef", m, StringComparison.Ordinal);
            Assert.DoesNotContain("   at ", m, StringComparison.Ordinal);
        });
        Assert.IsType<Completed>(recovered[^1]);
        Assert.DoesNotContain("First question", campaign.Service.Requests[^1].Body, StringComparison.Ordinal);
        Assert.DoesNotContain("4711", campaign.Settings.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreachableServicesAndMissingSettingsAreExplained()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Fails(new HttpRequestException("socket")).Fails(new HttpRequestException("socket"));

        var unreachable = await campaign.Assistant().AskAsync("Hello").ToListAsync();
        var noModel = await campaign.Assistant(campaign.Settings with { ChatModel = " " }).AskAsync("Hello").ToListAsync();
        var noAddress = await campaign.Assistant(campaign.Settings with { Endpoint = "ftp://ai.test" }).AskAsync("Hello").ToListAsync();

        Assert.Equal("The AI service at ai.test cannot be reached.", Assert.IsType<Failed>(Assert.Single(unreachable)).Message);
        Assert.Contains("chat model", Assert.IsType<Failed>(Assert.Single(noModel)).Message, StringComparison.Ordinal);
        Assert.Contains("address", Assert.IsType<Failed>(Assert.Single(noAddress)).Message, StringComparison.Ordinal);
        Assert.False(new AiSettings().IsChatReady);
        Assert.True(campaign.Settings is { IsChatReady: true, IsPictureReady: true });
    }

    [Fact]
    public async Task StoppingEarlyFreesTheAssistant()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Says("One", "Two").Says("Three");
        var assistant = campaign.Assistant();

        await using (var answer = assistant.AskAsync("Count").GetAsyncEnumerator())
        {
            Assert.True(await answer.MoveNextAsync());
        }

        Assert.Contains(new TextDelta("Three"), await assistant.AskAsync("Go on").ToListAsync());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await assistant.AskAsync("Late", new CancellationToken(true)).ToListAsync());
    }

    [Fact]
    public async Task PicturePromptsAreWrittenFromTheEntry()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Answers("""{"id":"x","object":"chat.completion","created":1,"model":"chat","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":" A grey harbor at dawn. "}}]}""");

        var prompt = await campaign.Assistant().DescribePictureAsync(campaign.Session.State.Get<CatalogEntry>("harbor")!);

        Assert.Equal("A grey harbor at dawn.", prompt);
        Assert.Contains("Smells of tar.", campaign.Service.Requests[0].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModelsAreListed()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Answers("""{"object":"list","data":[{"id":"zeta"},{"id":"alpha"}]}""").Answers("<html>", mediaType: "text/html");
        var catalog = new ModelCatalog(campaign.Service.Client());

        Assert.Equal(["alpha", "zeta"], await catalog.ListAsync(campaign.Settings with { Endpoint = "http://ai.test/v1/" }));
        Assert.Equal("http://ai.test/v1/models", campaign.Service.Requests[0].Address.ToString());
        await Assert.ThrowsAsync<RuleException>(() => catalog.ListAsync(campaign.Settings));
    }

    [Fact]
    public async Task PicturesArriveInlineOrAsAnAddress()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var pixel = HostedTable.Pixel();
        campaign.Service
            .Answers(JsonSerializer.Serialize(new { data = new[] { new { b64_json = Convert.ToBase64String(pixel) } } }))
            .Answers("""{"data":[{"url":"https://pictures.test/1.png"}]}""")
            .Sends(pixel);
        var generator = new PictureGenerator(campaign.Service.Client());

        Assert.Equal(pixel, await generator.CreateAsync("A harbor", campaign.Settings));
        Assert.Equal(pixel, await generator.CreateAsync("A harbor", campaign.Settings));

        Assert.Equal("""{"model":"picture","prompt":"A harbor","n":1}""", campaign.Service.Requests[0].Body);
        Assert.Equal("http://ai.test/v1/images/generations", campaign.Service.Requests[0].Address.ToString());
        Assert.Equal(("https://pictures.test/1.png", null), (campaign.Service.Requests[2].Address.ToString(), campaign.Service.Requests[2].Authorization));
    }

    [Fact]
    public async Task PicturesCanComeFromAnotherProviderWithItsOwnKey()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var answer = JsonSerializer.Serialize(new { data = new[] { new { b64_json = Convert.ToBase64String(HostedTable.Pixel()) } } });
        campaign.Service.Answers(answer).Answers(answer).Answers("""{"data":[{"id":"models/gemini-2.5-flash-image"}]}""");
        var gemini = campaign.Settings with { Endpoint = string.Empty, PictureEndpoint = $"{AiEndpoint.Gemini}/", PictureApiKey = "picture-key" };
        var generator = new PictureGenerator(campaign.Service.Client());

        await generator.CreateAsync("A harbor", gemini);
        await generator.CreateAsync("A harbor", campaign.Settings with { PictureEndpoint = "http://pictures.test/v1" });
        var models = await new ModelCatalog(campaign.Service.Client()).ListAsync(gemini.ForPictures);

        var requests = campaign.Service.Requests;
        Assert.True(gemini.IsPictureReady);
        Assert.Equal(["gemini-2.5-flash-image"], models);
        Assert.Equal(("https://generativelanguage.googleapis.com/v1beta/openai/images/generations", "Bearer picture-key"), (requests[0].Address.ToString(), requests[0].Authorization));
        Assert.Equal("""{"model":"picture","prompt":"A harbor","n":1,"response_format":"b64_json"}""", requests[0].Body);
        Assert.Equal(("http://pictures.test/v1/images/generations", null), (requests[1].Address.ToString(), requests[1].Authorization));
        Assert.Equal(("https://generativelanguage.googleapis.com/v1beta/openai/models", "Bearer picture-key"), (requests[2].Address.ToString(), requests[2].Authorization));
    }

    [Theory]
    [InlineData("", "", AiCampaign.Key)]
    [InlineData("http://ai.test/v1/", "", AiCampaign.Key)]
    [InlineData("", "picture-key", "picture-key")]
    [InlineData("http://pictures.test/v1", "", "")]
    [InlineData("http://pictures.test/v1", "picture-key", "picture-key")]
    public async Task TheKeyForTextsStaysWithItsProvider(string endpoint, string key, string expected)
    {
        await using var campaign = await AiCampaign.CreateAsync();

        var settings = campaign.Settings with { PictureEndpoint = endpoint, PictureApiKey = key };

        Assert.Equal(expected, settings.ForPictures.ApiKey);
        Assert.DoesNotContain("-key", settings.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"data":[{"url":"file:///C:/secret.png"}]}""")]
    [InlineData("""{"data":[{"b64_json":"PGh0bWw+"}]}""")]
    [InlineData("""{"data":[{"b64_json":"%%%"}]}""")]
    [InlineData("""{"data":[]}""")]
    [InlineData("nonsense")]
    public async Task AnythingButAPictureIsRefused(string answer)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Answers(answer);

        await Assert.ThrowsAsync<RuleException>(() => new PictureGenerator(campaign.Service.Client()).CreateAsync("A harbor", campaign.Settings));

        Assert.Single(campaign.Service.Requests);
    }

    [Fact]
    public async Task OversizedPicturesAreRefused()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Answers("""{"data":[{"url":"https://pictures.test/1.png"}]}""").Sends([.. HostedTable.Pixel(), .. new byte[Infrastructure.Storage.PictureFormat.MaxBytes]]);

        var refused = await Assert.ThrowsAsync<RuleException>(() => new PictureGenerator(campaign.Service.Client()).CreateAsync("A harbor", campaign.Settings));

        Assert.Contains("too large", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExternalAssistantsUseTheSameTools()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        await using var host = await McpHost.StartAsync(campaign.Session, port: 0);
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = host.Address, AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {host.Token}" } }));

        var tools = await client.ListToolsAsync();
        var read = await client.CallToolAsync("read_entry", new Dictionary<string, object?> { ["entry"] = "spy" });
        var proposed = await client.CallToolAsync("propose_changes", new Dictionary<string, object?> { ["id"] = "spy", ["reason"] = "Test", ["snippets"] = new[] { new { text = "Knows @Anna." } } });

        Assert.Equal(new CampaignTools(campaign.Session).Functions.Select(f => f.Name).Order(), tools.Select(t => t.Name).Order());
        Assert.Contains("\n[Truth] (hidden from all players) He is a double agent.\n", Assert.IsType<TextContentBlock>(Assert.Single(read.Content)).Text, StringComparison.Ordinal);
        Assert.NotEqual(true, proposed.IsError);
        Assert.Equal("Knows @[Anna](anna).", Assert.Single(campaign.Session.State.All<Proposal>()).Entry.Snippets[2].Text);
    }

    [Theory]
    [InlineData(true, null, null, HttpStatusCode.OK)]
    [InlineData(true, "localhost", null, HttpStatusCode.OK)]
    [InlineData(false, null, null, HttpStatusCode.Unauthorized)]
    [InlineData(true, "evil.example", null, HttpStatusCode.Forbidden)]
    [InlineData(true, "127.0.0.1.evil.example", null, HttpStatusCode.Forbidden)]
    [InlineData(true, null, "http://evil.example", HttpStatusCode.Forbidden)]
    [InlineData(true, null, "http://localhost:3000", HttpStatusCode.Forbidden)]
    [InlineData(true, null, "null", HttpStatusCode.Forbidden)]
    public async Task TheMcpServerRefusesStrangers(bool hasToken, string? hostName, string? origin, HttpStatusCode expected)
    {
        await using var campaign = await AiCampaign.CreateAsync();
        await using var host = await McpHost.StartAsync(campaign.Session, port: 0);
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, host.Address)
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""", new MediaTypeHeaderValue("application/json")),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", hasToken ? host.Token : "guess");
        request.Headers.Host = hostName is null ? null : $"{hostName}:{host.Address.Port}";
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response = await http.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("127.0.0.1", host.Address.Host);
    }

    [Fact]
    public async Task TheMcpTokenBelongsToTheCampaign()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        await using var other = await AiCampaign.CreateAsync();
        string token;
        await using (var first = await McpHost.StartAsync(campaign.Session, port: 0))
        {
            token = first.Token;
        }

        await campaign.ReopenAsync();
        await using var again = await McpHost.StartAsync(campaign.Session, port: 0);
        await using var foreign = await McpHost.StartAsync(other.Session, port: 0);

        Assert.Equal(token, again.Token);
        Assert.NotEqual(token, foreign.Token);
    }

    [Fact]
    public async Task AcceptingAnOldProposalDoesNotBringBackWhatWasDeleted()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        var tools = new CampaignTools(campaign.Session);
        await AiCampaign.UseAsync(tools, "propose_changes", new { id = "harbor", snippets = new[] { new { title = "At night", text = "A nice fire." } } });
        var proposal = Assert.Single(campaign.Session.State.All<Proposal>());
        var harbor = campaign.Session.State.Get<CatalogEntry>("harbor")!;

        var merged = proposal.ApplyTo(harbor with { Snippets = [new Snippet { Id = "later", Text = "Written since." }] });

        Assert.Equal(["Written since.", "A nice fire."], merged.Snippets.Select(s => s.Text));
    }
}
