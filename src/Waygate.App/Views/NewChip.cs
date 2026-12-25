using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public static class NewChip
{
    public static Border Make() => Ui.Chip(Tr("New"), "AccentBrush", "OnAccentBrush");
}
