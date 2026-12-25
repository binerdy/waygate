using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

// The Dungeon Master writes what happened on one evening, next to everything that was logged.
internal sealed partial class RecordEditor : UserControl
{
    private readonly GameContext game;
    private readonly Draft<SessionRecord> draft;
    private readonly Action closed;
    private readonly ContentControl warning = new() { IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private string? replaced;
    private bool includesPrivate;

    public RecordEditor(GameContext game, SessionRecord record, UIElement events, Action closed)
    {
        this.game = game;
        this.closed = closed;
        this.draft = new Draft<SessionRecord>(game, record, r => new PutDocument(r, "Write a record"));
        this.IsTabStop = false;
        var form = new Live(game, () => LiveKey.Of(this.draft.Sync(), this.draft.Value.IsPublished, this.replaced), this.Form);
        this.Content = Ui.Columns("*,330", 18, Ui.Scroll(form), Ui.Rows("Auto,*", 10, Ui.Label(Tr("What was logged")), Ui.Scroll(events)));
    }

    private SessionRecord Written => this.draft.Value;

    private Border Form()
    {
        this.Warn();
        var hasPrivate = RecordFacts.HasPrivate(this.game, this.Written.Day);
        return Ui.Card(
            Ui.Column(
                12,
                Ui.Columns("*,Auto", 10, Ui.Soft(this.Written.Day.ToString("D", Words.Culture)), Ui.Chip(this.Written.IsPublished ? Tr("Your players read it") : Tr("Only you see it"))),
                Ui.Input(this.Written.Title, t => this.draft.Edit(r => r with { Title = t }), Tr("The night on the causeway"), header: Tr("Title")),
                new ReferenceBox(this.game, this.Written.Text, this.Write, Tr("What happened so far…"), 320),
                this.warning,
                hasPrivate ? Ui.Tick(Tr("Include what only some of them know"), this.includesPrivate, this.IncludePrivate) : null,
                Ui.Flow(
                    8,
                    Ui.Button(Tr("Add what was logged"), this.AddFacts, Glyph.Add),
                    Ui.Button(Tr("Let the assistant write"), this.DraftAsync, Glyph.Bot),
                    this.replaced is null ? null : Ui.Link(Tr("Bring back my text"), this.BringBack)),
                Ui.Line(),
                Ui.Flow(
                    8,
                    this.Written.IsPublished ? Ui.Button(Tr("Take it back"), () => this.PublishAsync(false), Glyph.EyeOff) : Ui.Primary(Tr("Publish"), () => this.PublishAsync(true), Glyph.Eye).Tip(Tr("Your players find it in their journal.")),
                    Ui.Button(Tr("Done"), this.CloseAsync, Glyph.Check),
                    Ui.Button(Tr("Remove"), this.RemoveAsync, Glyph.Delete))),
            20);
    }

    private void Write(string text)
    {
        this.draft.Edit(r => r with { Text = text });
        this.Warn();
    }

    private void Warn()
    {
        var names = SecretNames.In(this.game.State, this.Written.Text);
        var warned = Ui.Column(
            6,
            Ui.Text(Tr($"Not all of your players know: {string.Join(", ", names.Select(n => n.Name))}"), 13),
            Ui.Button(Tr("Hide these names from them"), () => this.Replace(SecretNames.Link(this.game.State, this.Written.Text)), Glyph.Lock));
        this.warning.Content = names.Count == 0 ? null : PrivateMark.Frame(warned);
    }

    private void IncludePrivate(bool isOn) => this.includesPrivate = isOn;

    private void AddFacts() => this.Replace(string.Join("\n\n", new[] { this.Written.Text.Trim(), RecordFacts.Of(this.game, this.Written.Day, this.includesPrivate) }.Where(t => t.Length > 0)));

    private void BringBack()
    {
        var text = this.replaced!;
        this.replaced = null;
        this.draft.Edit(r => r with { Text = text }, true);
    }

    private void Replace(string text)
    {
        this.replaced = this.Written.Text.Trim().Length > 0 && this.Written.Text != text ? this.Written.Text : null;
        this.draft.Edit(r => r with { Text = text }, true);
    }

    private async Task DraftAsync()
    {
        var ai = this.game.Services.Settings.Ai;
        if (!ai.IsChatReady)
        {
            Toaster.Fail(Tr("Enter an endpoint and a model in the settings first."));
            return;
        }

        var day = this.Written.Day;
        var before = this.game.State.All<SessionRecord>().Where(r => r.Day < day && r.Text.Length > 0).MaxBy(r => r.Day)?.Text ?? string.Empty;
        var text = await new CampaignAssistant(this.game.Session, ai).WriteRecordAsync(RecordFacts.Of(this.game, day, this.includesPrivate), RecordFacts.Rolls(this.game, day), this.Written.Text, before);
        this.Replace(text);
    }

    private async Task PublishAsync(bool isPublished)
    {
        await this.draft.FlushAsync();
        await this.game.SendAsync(new PublishRecord(this.Written.Id, isPublished));
    }

    private async Task CloseAsync()
    {
        await this.draft.FlushAsync();
        this.closed();
    }

    private async Task RemoveAsync()
    {
        if (await Ask.ConfirmAsync(Tr("Remove this record?"), Tr("The log keeps everything that happened."), Tr("Remove")))
        {
            await this.draft.FlushAsync();
            await this.game.SendAsync(new RemoveDocument(this.Written.Id));
            this.closed();
        }
    }
}
