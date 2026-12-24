using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;
using Windows.ApplicationModel.DataTransfer;

namespace Waygate.App.Views;

public sealed partial class McpCard : UserControl
{
    // One server per running app; it outlives the page that switched it on.
    private static McpHost? host;

    private readonly GameContext game;

    public McpCard(GameContext game)
    {
        this.game = game;
        this.Render();
    }

    public static async Task StopAsync()
    {
        if (host is { } running)
        {
            host = null;
            await running.DisposeAsync();
        }
    }

    private static async Task StartAsync(IGameSession session) => host = await McpHost.StartAsync(session);

    private static TextBlock Selectable(string text)
    {
        var block = Ui.Text(text, 13);
        block.IsTextSelectionEnabled = true;
        return block;
    }

    private void Render()
    {
        var body = host is null
            ? Ui.Column(10, Ui.Soft(Tr("Other AI apps on this computer can read your campaign and leave suggestions through the Model Context Protocol (MCP).")), Ui.Button(Tr("Allow it"), async () =>
            {
                await StartAsync(this.game.Session);
                this.Render();
            }, Glyph.Link))
            : Ui.Column(8,
                Ui.Label(Tr("Address")),
                Selectable(host.Address.ToString()),
                Ui.Label(Tr("Access key (header Authorization: Bearer …)")),
                Selectable("••••••••••••"),
                Ui.Row(8, Ui.Button(Tr("Copy the key"), () =>
                {
                    var package = new DataPackage();
                    package.SetText(host.Token);
                    Clipboard.SetContent(package);
                    Toaster.Say(Tr("Copied. Anyone with this key can read your campaign while this is on."));
                }, Glyph.Copy), Ui.Button(Tr("Stop"), async () =>
                {
                    await StopAsync();
                    this.Render();
                })));
        this.Content = Ui.Section(Tr("Other AI apps"), body);
    }
}
