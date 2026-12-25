using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class AssistantPage : UserControl
{
    private readonly GameContext game;
    private readonly AssistantTalk assistant;
    private readonly StackPanel talk = new() { Spacing = 12 };
    private readonly List<AssistantCard> cards = [];
    private readonly ScrollViewer scroll;
    private readonly FrameworkElement hints;
    private readonly Border send = new() { VerticalAlignment = VerticalAlignment.Bottom };
    private readonly TextBox input;
    private bool? showsStop;

    public AssistantPage(GameContext game)
    {
        this.game = game;
        this.assistant = game.Assistant;
        this.scroll = Ui.Scroll(this.talk);
        this.input = Ui.Input(this.assistant.Question, t => this.assistant.Question = t, game.IsDungeonMaster ? Tr("Ask about your campaign…") : Tr("Ask about your character, the rules or your turn…"), true);
        this.hints = Ui.Flow(6, (game.IsDungeonMaster ? IdeasForDungeonMasters() : IdeasForPlayers()).Select(i => Ui.Button(i, () => this.input.Text = i)));
        var chat = Ui.Rows("Auto,*,Auto,Auto", 12, Ui.Title(Tr("Assistant")), this.scroll, this.hints, Ui.Columns("*,Auto", 8, this.input, this.send));
        var proposals = new Live(game, () => LiveKey.Of(game.State.All<Proposal>(), game.State.All<BattleProposal>(), game.Suggestions?.Open), this.Proposals);
        this.Content = Ui.Columns("*,360", 24, chat, Ui.Scroll(Ui.Column(16, proposals, new McpCard(game)))).Margin(24, 24, 24, 24);
        this.talk.Children.Add(Ui.Soft(this.Greeting()));
        this.Loaded += (_, _) =>
        {
            this.assistant.Changed += this.OnTalked;
            this.assistant.IsWatched = true;
            this.Show();
        };
        this.Unloaded += (_, _) =>
        {
            this.assistant.Changed -= this.OnTalked;
            this.assistant.IsWatched = false;
        };
        this.Show();
    }

    private static string[] IdeasForDungeonMasters() =>
    [
        Tr("Suggest three hooks for our next session, based on what is still open."),
        Tr("Invent an innkeeper with a secret who fits into this world."),
        Tr("Which people have no connection to anything yet? Suggest links."),
        Tr("Prepare a moderate battle for our party that fits the current story."),
    ];

    private static string[] IdeasForPlayers() =>
    [
        Tr("What is still missing on my character? Suggest how to complete it."),
        Tr("Settle the comments of my Dungeon Master and suggest the changes."),
        Tr("What can I do right now, and what would you do?"),
        Tr("Write a note about what we found out so far."),
    ];

    private string Greeting()
    {
        if (!this.game.Services.Settings.Ai.IsChatReady)
        {
            return Tr("Enter an endpoint and a model under Settings first. A local model through Ollama works too.");
        }

        return this.game.IsDungeonMaster
            ? Tr("I know your catalog, its connections, the characters and the rules. I only suggest; nothing changes until you accept it.")
            : Tr("I know your character, your notes, the rules and what your character knows, and nothing beyond that. I only suggest; nothing happens until you accept it.");
    }

    private async Task AskAsync()
    {
        var text = this.input.Text.Trim();
        if (text.Length > 0 && !this.assistant.IsRunning && this.game.Services.Settings.Ai.IsChatReady)
        {
            this.input.Text = string.Empty;
        }

        if (text.Length > 0)
        {
            await this.assistant.AskAsync(text);
        }
    }

    private void OnTalked(object? sender, EventArgs e) => this.Show();

    private void Show()
    {
        foreach (var turn in this.assistant.Turns.Skip(this.cards.Count))
        {
            var card = new AssistantCard(this.game, turn);
            this.cards.Add(card);
            this.talk.Children.Add(card);
        }

        if (this.cards.Count > 0)
        {
            this.cards[^1].Show();
        }

        this.hints.Visibility = this.cards.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        this.ShowSend();
        this.scroll.ChangeView(null, this.scroll.ScrollableHeight + 400, null, true);
    }

    // A button that is replaced with every word of the answer could not be clicked.
    private void ShowSend()
    {
        if (this.showsStop == this.assistant.IsRunning)
        {
            return;
        }

        this.showsStop = this.assistant.IsRunning;
        this.send.Child = this.assistant.IsRunning ? Ui.Button(Tr("Stop"), this.assistant.StopAsync, Glyph.Clear) : Ui.Primary(Tr("Ask"), this.AskAsync, Glyph.Send);
    }

    private Border Proposals()
    {
        List<Border> open =
        [
            .. this.game.State.All<Proposal>().OrderBy(p => p.At).Select(this.ProposalCard),
            .. this.game.State.All<BattleProposal>().OrderBy(p => p.At).Select(this.BattleCard),
            .. this.game.Suggestions is { } box ? box.Open.Select(s => SuggestionCard.Build(this.game, box, s)) : [],
        ];
        var nothing = this.game.IsDungeonMaster ? Tr("When the assistant suggests something new for your world, it waits here for your decision.") : Tr("When the assistant prepares something for you, it waits here for your decision.");
        return Ui.Section(Tr("Suggestions"), open.Count == 0 ? Ui.Soft(nothing) : Ui.Column(12, open));
    }

    private Border BattleCard(BattleProposal proposal)
    {
        var battle = proposal.Battle;
        return Ui.Card(Ui.Column(8,
            Ui.Row(8, Ui.Chip(Tr("Battle")), Ui.Soft(Tr("New"))),
            Ui.Heading(battle.Name),
            proposal.Reason.Length > 0 ? Ui.Soft(proposal.Reason, 12) : null,
            Ui.Column(2, battle.Combatants.Select(c => Ui.Text(Tr($"{c.Name} · {c.MaxHitPoints} HP · AC {c.ArmorClass} · CR {CreaturePicker.Challenge(c.Challenge)}"), 13))),
            battle.Notes.Length > 0 ? Prose.Folded(battle.Notes, 13) : null,
            Ui.Row(8, Ui.Primary(Tr("Accept"), async () =>
            {
                if ((await this.game.SendAsync(new PutDocument(battle, $"Prepare {battle.Name}"))).IsAccepted)
                {
                    await this.game.SendAsync(new RemoveDocument(proposal.Id));
                    Toaster.Say(Tr($"{battle.Name} waits under Battles."));
                }
            }, Glyph.Check), Ui.Button(Tr("Discard"), () => this.game.SendAsync(new RemoveDocument(proposal.Id))))), 14, "PanelRaisedBrush");
    }

    private Border ProposalCard(Proposal proposal)
    {
        var entry = proposal.Entry;
        var known = this.game.State.Get<CatalogEntry>(entry.Id);
        bool IsNew(string partId) => !proposal.KnownPartIds.Contains(partId);
        return Ui.Card(Ui.Column(8, [
            Ui.Row(8, Ui.Chip(Tr(entry.Kind)), Ui.Soft(known is null ? Tr("New") : Tr("Change"))),
            Ui.Heading(entry.Name),
            proposal.Reason.Length > 0 ? Ui.Soft(proposal.Reason, 12) : null,
            .. entry.Snippets.Where(s => IsNew(s.Id)).Select(s => Ui.Rich(s.Text, this.game.Open, 13)),
            .. entry.Relations.Where(r => IsNew(r.Id)).Select(r => Ui.Soft($"{r.Label} → {this.game.State.Get<CatalogEntry>(r.TargetId)?.Name ?? this.game.State.Get<Character>(r.TargetId)?.Name}", 12)),
            Ui.Row(8, Ui.Primary(Tr("Accept"), async () =>
            {
                if ((await this.game.SendAsync(new PutDocument(proposal.ApplyTo(this.game.State.Get<CatalogEntry>(entry.Id)), $"Accept {entry.Name}"))).IsAccepted)
                {
                    await this.game.SendAsync(new RemoveDocument(proposal.Id));
                    Toaster.Say(Tr($"{entry.Name} is part of your story."));
                }
            }, Glyph.Check), Ui.Button(Tr("Discard"), () => this.game.SendAsync(new RemoveDocument(proposal.Id))))
        ]), 14, "PanelRaisedBrush");
    }
}
