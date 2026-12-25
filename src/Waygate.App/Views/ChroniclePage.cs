using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public sealed partial class ChroniclePage : UserControl
{
    public ChroniclePage(GameContext game)
    {
        var chronicle = new ChronicleView(game);
        this.Content = Ui.Rows("Auto,*", 12, Ui.Columns("*,Auto", 12, Ui.Title(Tr("Chronicle")), Ui.Input(string.Empty, chronicle.Search, Tr("Search")).At(width: 260).Align(HorizontalAlignment.Right)), chronicle).Margin(24, 24, 24, 24);
    }
}
