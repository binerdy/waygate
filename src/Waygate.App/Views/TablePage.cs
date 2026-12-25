using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class TablePage : UserControl
{
    private readonly GameContext game;
    private readonly SignalPlayer signals;
    private readonly Action<string> show;

    public TablePage(GameContext game, SignalPlayer signals, Action<string> show)
    {
        this.game = game;
        this.signals = signals;
        this.show = show;
        this.Content = new Live(game, () => LiveKey.Of(this.Scene.Kind, this.Scene.TargetId, this.Scene.Caption, this.HasBattle), this.Render);
    }

    private Scene Scene => this.game.State.Scene;

    private bool HasBattle => this.Scene.Kind == SceneKind.Battle && this.game.State.Get<Battle>(this.Scene.TargetId) is not null;

    private UIElement Render()
    {
        if (this.HasBattle)
        {
            return new BattleView(this.game, this.signals, this.Scene.TargetId!);
        }

        return this.game.IsDungeonMaster
            ? Ui.Columns("*,340", 0, this.Stage(), Ui.Scroll(new TableTools(this.game, this.show), 16))
            : this.Stage();
    }

    private Grid Stage()
    {
        UIElement shown = this.Scene switch
        {
            { Kind: SceneKind.Picture, TargetId: { } id } => new PictureView(this.game, id, Stretch.Uniform).Margin(24, 24, 24, 12),
            { Kind: SceneKind.Map, TargetId: { } id } when this.game.State.Get<GameMap>(id) is not null => new MapStage(this.game, id),
            _ => new PartyView(this.game, this.show),
        };
        var caption = this.Scene.Kind != SceneKind.Nothing && this.Scene.Caption.Length > 0 ? Ui.Rich(this.Scene.Caption, this.game.Open, 18) : null;
        caption?.TextAlignment = TextAlignment.Center;
        var tools = this.game.IsDungeonMaster && this.Scene.Kind != SceneKind.Nothing
            ? Ui.Button(Tr("Clear the table"), () => this.game.SendAsync(new ShowScene(SceneKind.Nothing, null, string.Empty, [])), Glyph.EyeOff).Align(HorizontalAlignment.Center)
            : null;
        return Ui.Rows("*,Auto", 0, shown, Ui.Column(8, caption, tools).Margin(24, 4, 24, 16));
    }
}
