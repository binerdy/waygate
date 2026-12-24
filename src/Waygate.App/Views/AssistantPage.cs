using System.Text;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

public sealed partial class AssistantPage : UserControl
{
    private static readonly string[] Ideas =
    [
        "Suggest three hooks for our next session, based on what is still open.",
        "Invent an innkeeper with a secret who fits into this world.",
        "Which people have no connection to anything yet? Suggest links.",
        "Prepare a moderate battle for our party that fits the current story.",
    ];

    private readonly GameContext game;
    private readonly StackPanel talk = new() { Spacing = 12 };
    private readonly ScrollViewer scroll;
    private readonly FrameworkElement hints;
    private CampaignAssistant? assistant;
    private AiSettings? used;
    private string question = string.Empty;

    public AssistantPage(GameContext game)
    {
        this.game = game;
        this.scroll = Ui.Scroll(this.talk);
        var input = Ui.Input(string.Empty, t => this.question = t, "Ask about your campaign…", true);
        var send = Ui.Primary("Ask", async () =>
        {
            var text = this.question.Trim();
            if (text.Length > 0)
            {
                input.Text = string.Empty;
                await this.AskAsync(text);
            }
        }, Glyph.Send);
        send.VerticalAlignment = VerticalAlignment.Bottom;
        this.hints = Ui.Flow(6, Ideas.Select(i => Ui.Button(i, () => input.Text = i)));
        var chat = Ui.Rows("Auto,*,Auto,Auto", 12, Ui.Title("Assistant"), this.scroll, this.hints, Ui.Columns("*,Auto", 8, input, send));
        var proposals = new Live(game, () => LiveKey.Of(game.State.All<Proposal>(), game.State.All<BattleProposal>()), this.Proposals);
        this.Content = Ui.Columns("*,360", 24, chat, Ui.Scroll(Ui.Column(16, proposals, new McpCard(game)))).Margin(24, 24, 24, 24);
        this.talk.Children.Add(Ui.Soft(game.Services.Settings.Ai.IsChatReady
            ? "I know your catalog, its connections, the characters and the rules. I only suggest; nothing changes until you accept it."
            : "Enter an endpoint and a model under Settings first. A local model through Ollama works too."));
    }

    private async Task AskAsync(string text)
    {
        var settings = this.game.Services.Settings.Ai;
        if (!settings.IsChatReady)
        {
            Toaster.Fail("Enter an endpoint and a model in the settings first.");
            return;
        }

        if (this.assistant is null || this.used != settings)
        {
            this.assistant = new CampaignAssistant(this.game.Session, settings);
            this.used = settings;
        }

        var mine = Ui.Card(Ui.Text(text), 12, "AccentSoftBrush").Align(HorizontalAlignment.Right);
        mine.MaxWidth = 620;
        var tools = Ui.Soft("Thinking…", 12);
        var answer = new Border();
        this.hints.Visibility = Visibility.Collapsed;
        this.talk.Children.Add(mine);
        this.talk.Children.Add(Ui.Card(Ui.Column(6, tools, answer), 14));
        var written = new StringBuilder();
        await foreach (var step in this.assistant.AskAsync(text))
        {
            switch (step)
            {
                case TextDelta delta: written.Append(delta.Text); answer.Child = this.Answer(written.ToString()); break;
                case ToolUsed tool: tools.Text = tool.Summary; break;
                case ProposalCreated: tools.Text = "Added a suggestion on the right."; break;
                case Failed failed: answer.Child = Ui.Text(failed.Message, 15, "DangerBrush"); break;
                default: tools.Text = string.Empty; tools.Visibility = Visibility.Collapsed; break;
            }

            this.scroll.ChangeView(null, this.scroll.ScrollableHeight + 400, null, true);
        }
    }

    private TextBlock Answer(string text)
    {
        var block = Ui.Rich(Markdown.Tidy(text), this.game.Open, 15);
        block.IsTextSelectionEnabled = true;
        return block;
    }

    private Border Proposals()
    {
        List<Border> open =
        [
            .. this.game.State.All<Proposal>().OrderBy(p => p.At).Select(this.ProposalCard),
            .. this.game.State.All<BattleProposal>().OrderBy(p => p.At).Select(this.BattleCard),
        ];
        return Ui.Section("Suggestions", open.Count == 0 ? Ui.Soft("When the assistant suggests something new for your world, it waits here for your decision.") : Ui.Column(12, open));
    }

    private Border BattleCard(BattleProposal proposal)
    {
        var battle = proposal.Battle;
        return Ui.Card(Ui.Column(8,
            Ui.Row(8, Ui.Chip("Battle"), Ui.Soft("New")),
            Ui.Heading(battle.Name),
            proposal.Reason.Length > 0 ? Ui.Soft(proposal.Reason, 12) : null,
            Ui.Column(2, battle.Combatants.Select(c => Ui.Text($"{c.Name} · {c.MaxHitPoints} HP · AC {c.ArmorClass} · CR {CreaturePicker.Challenge(c.Challenge)}", 13))),
            battle.Notes.Length > 0 ? Prose.Folded(battle.Notes, 13) : null,
            Ui.Row(8, Ui.Primary("Accept", async () =>
            {
                if ((await this.game.SendAsync(new PutDocument(battle, $"Prepare {battle.Name}"))).IsAccepted)
                {
                    await this.game.SendAsync(new RemoveDocument(proposal.Id));
                    Toaster.Say($"{battle.Name} waits under Battles.");
                }
            }, Glyph.Check), Ui.Button("Discard", () => this.game.SendAsync(new RemoveDocument(proposal.Id))))), 14, "PanelRaisedBrush");
    }

    private Border ProposalCard(Proposal proposal)
    {
        var entry = proposal.Entry;
        var known = this.game.State.Get<CatalogEntry>(entry.Id);
        bool IsNew(string partId) => !proposal.KnownPartIds.Contains(partId);
        return Ui.Card(Ui.Column(8, [
            Ui.Row(8, Ui.Chip(entry.Kind), Ui.Soft(known is null ? "New" : "Change")),
            Ui.Heading(entry.Name),
            proposal.Reason.Length > 0 ? Ui.Soft(proposal.Reason, 12) : null,
            .. entry.Snippets.Where(s => IsNew(s.Id)).Select(s => Ui.Rich(s.Text, this.game.Open, 13)),
            .. entry.Relations.Where(r => IsNew(r.Id)).Select(r => Ui.Soft($"{r.Label} → {this.game.State.Get<CatalogEntry>(r.TargetId)?.Name ?? this.game.State.Get<Character>(r.TargetId)?.Name}", 12)),
            Ui.Row(8, Ui.Primary("Accept", async () =>
            {
                if ((await this.game.SendAsync(new PutDocument(proposal.ApplyTo(this.game.State.Get<CatalogEntry>(entry.Id)), $"Accept {entry.Name}"))).IsAccepted)
                {
                    await this.game.SendAsync(new RemoveDocument(proposal.Id));
                    Toaster.Say($"{entry.Name} is part of your story.");
                }
            }, Glyph.Check), Ui.Button("Discard", () => this.game.SendAsync(new RemoveDocument(proposal.Id))))
        ]), 14, "PanelRaisedBrush");
    }
}
