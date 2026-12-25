using Waygate.App.Services;
using Waygate.App.Sounds;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed partial class NewsLayer : UserControl
{
    private const double CardWidth = 400;

    private readonly GameContext game;
    private readonly Func<bool> isAtTable;
    private readonly Action goToTable;
    private readonly List<string> messages = [];
    private DateTimeOffset? heard;
    private LiveKey seen;
    private bool showsScene;

    public NewsLayer(GameContext game, Func<bool> isAtTable, Action goToTable)
    {
        this.game = game;
        this.isAtTable = isAtTable;
        this.goToTable = goToTable;
        this.IsTabStop = false;
        this.HorizontalAlignment = HorizontalAlignment.Right;
        this.VerticalAlignment = VerticalAlignment.Top;
        this.seen = this.SceneKey();
        this.heard = this.LatestAt();
        this.Loaded += (_, _) => game.Changed += this.OnChanged;
        this.Unloaded += (_, _) => game.Changed -= this.OnChanged;
        this.Render();
    }

    private Scene Scene => this.game.State.Scene;

    private static Border Card(string brush, UIElement content)
    {
        var card = Ui.Card(content, 16, "PanelRaisedBrush").At(width: CardWidth);
        card.BorderBrush = Ui.Brush(brush);
        card.BorderThickness = new Thickness(2);
        card.CornerRadius = new CornerRadius(14);
        return card;
    }

    private LiveKey SceneKey() => LiveKey.Of(this.Scene.Kind, this.Scene.TargetId, this.Scene.Caption);

    // Null until the campaign has arrived for the first time; everything in it is old then.
    private DateTimeOffset? LatestAt() => this.game.State.Get<CampaignInfo>(CampaignInfo.FixedId) is null ? null : this.game.State.All<LogEntry>().Select(l => l.At).DefaultIfEmpty().Max();

    private void OnChanged(object? sender, EventArgs e)
    {
        var isChanged = this.Listen();
        var current = this.SceneKey();
        if (!current.Equals(this.seen))
        {
            this.seen = current;
            this.showsScene = this.Scene.Kind != SceneKind.Nothing;
            isChanged = true;
        }

        if (this.showsScene && this.isAtTable())
        {
            this.showsScene = false;
            isChanged = true;
        }

        if (isChanged)
        {
            this.Render();
        }
    }

    private bool Listen()
    {
        var latest = this.LatestAt();
        if (this.heard is not { } before || latest is null)
        {
            this.heard = latest;
            return false;
        }

        this.heard = latest > before ? latest : before;
        var arrived = this.game.State.All<LogEntry>().Where(l => l.At > before && l.PictureId is null && PrivateMark.IsPrivate(l)).OrderBy(l => l.At).Select(l => l.Id).ToList();
        var gone = this.messages.RemoveAll(id => this.game.State.Get<LogEntry>(id) is null);
        this.messages.AddRange(arrived);
        if (arrived.Count > 0)
        {
            this.game.Services.Sounds.Play(SoundKind.Focus, ThemeService.Current.Id);
        }

        return arrived.Count + gone > 0;
    }

    private void Render() => this.Content = Ui.Column(12, [
        this.showsScene ? this.SceneCard() : null,
        .. this.messages.Select(id => this.game.State.Get<LogEntry>(id)).OfType<LogEntry>().Select(this.Message),
    ]).Margin(0, 16, 16);

    private Border SceneCard()
    {
        var pictureId = this.Scene.Kind switch
        {
            SceneKind.Picture => this.Scene.TargetId,
            SceneKind.Map => this.game.State.Get<GameMap>(this.Scene.TargetId)?.PictureId,
            _ => null,
        };
        var caption = this.Scene.Caption;
        var title = this.Scene.Kind == SceneKind.Battle ? Tr("A battle begins!") : Tr("Your Dungeon Master shows something");
        return Card("AccentBrush", Ui.Column(12,
            Ui.Columns("*,Auto", 8, Ui.Text(title, 14, "AccentBrush", true), this.CloseButton(() => this.showsScene = false)),
            pictureId is null ? null : PictureDialog.Opener(this.game, pictureId, caption, 240),
            caption.Length > 0 ? Ui.Rich(caption, this.game.Open, 15) : null,
            Ui.Primary(Tr("Go to the table"), this.LeaveForTableAsync, Glyph.Table)));
    }

    private Border Message(LogEntry entry) => Card(PrivateMark.Brush, Ui.Column(10,
        Ui.Columns("*,Auto", 8, PrivateMark.Label(this.game, entry), this.CloseButton(() => this.messages.Remove(entry.Id))),
        this.Words(entry)));

    private ScrollViewer Words(LogEntry entry)
    {
        var text = Ui.Scroll(Ui.Rich(entry.Text, this.game.Open, 16));
        text.MaxHeight = 300;
        return text;
    }

    private Button CloseButton(Action close) => Ui.IconButton(Glyph.Clear, Tr("Close"), () =>
    {
        close();
        this.DispatcherQueue.TryEnqueue(this.Render);
    });

    private Task LeaveForTableAsync()
    {
        this.DispatcherQueue.TryEnqueue(() => this.goToTable());
        return Task.CompletedTask;
    }
}
