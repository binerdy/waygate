using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Dice;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

public static class SettingsView
{
    public static async Task ShowAsync(AppServices services) =>
        await Ask.ShowAsync("Settings", Ui.Scroll(Build(services, null)).At(width: 520, height: 560), null, "Done");

    public static UIElement Build(AppServices services, GameContext? game)
    {
        var settings = services.Settings;
        var looks = Ui.Section("Look", Ui.Column(12,
            Ui.Flow(8, ThemePalette.All.Select(p => Ui.Button(p.Name, async () =>
            {
                await services.ChangeAsync(s => s with { ThemeId = p.Id, FollowsCampaignTheme = game is null && s.FollowsCampaignTheme });
                ThemeService.Apply(p.Id);
            }, ink: p.Id == ThemeService.Current.Id ? "AccentBrush" : "TextBrush"))),
            Ui.Toggle("Use the look the Dungeon Master chose", settings.FollowsCampaignTheme, on => _ = services.ChangeAsync(s => s with { FollowsCampaignTheme = on })),
            Ui.Toggle("Sounds", settings.HasSound, on => _ = services.ChangeAsync(s => s with { HasSound = on }))));
        return Ui.Column(18, Ui.Section("Your dice", DicePicker(services, game)), looks, Ui.Section("AI", AiForm(services)));
    }

    private static Live DicePickerLive(GameContext game, Func<UIElement> render) => new(game, () => LiveKey.Of(game.Services.Settings.DiceSkinId, ThemeService.Current.Id), render);

    private static UIElement DicePicker(AppServices services, GameContext? game)
    {
        if (game is not null)
        {
            return DicePickerLive(game, () => Skins(services, game, game.Refresh));
        }

        var holder = new ContentControl { IsTabStop = false };
        void Refresh() => holder.Content = Skins(services, null, Refresh);
        Refresh();
        return holder;
    }

    private static FlowPanel Skins(AppServices services, GameContext? game, Action refresh) => Ui.Flow(10, DiceSkin.All.Select(skin => Ui.Pick(
        Ui.Column(4, new DiePreview { Sides = 20, SkinId = skin.Id, Width = 84, Height = 84 }, Center(Ui.Text(skin.Name, 13)), Center(Ui.Soft(ThemePalette.Find(skin.Theme).Name, 11))),
        services.Settings.DiceSkinId == skin.Id,
        async () =>
        {
            await services.ChangeAsync(s => s with { DiceSkinId = skin.Id });
            if (game is { IsDungeonMaster: false })
            {
                await game.SendAsync(new ChooseDiceSkin(skin.Id));
            }

            refresh();
        },
        skin.Name)));

    private static TextBlock Center(TextBlock block) => block.Align(HorizontalAlignment.Center);

    private static StackPanel AiForm(AppServices services)
    {
        void Change(Func<AiSettings, AiSettings> edit) => _ = services.ChangeAsync(s => s with { Ai = edit(s.Ai) });
        var ai = services.Settings.Ai;
        var key = new PasswordBox { Password = ai.ApiKey, PlaceholderText = "Empty for a local model", Header = Ui.Soft("API key", 12), CornerRadius = new CornerRadius(8) };
        key.PasswordChanged += (_, _) => Change(a => a with { ApiKey = key.Password });
        var chat = Ui.Input(ai.ChatModel, t => Change(a => a with { ChatModel = t.Trim() }), "Model for texts", header: "Chat model");
        var picture = Ui.Input(ai.PictureModel, t => Change(a => a with { PictureModel = t.Trim() }), "Optional", header: "Picture model");
        return Ui.Column(12,
            Ui.Soft("Any OpenAI-compatible service works, including Ollama on your own computer. The key stays on this machine, encrypted for your account where the system supports it."),
            Ui.Input(ai.Endpoint, t => Change(a => a with { Endpoint = t.Trim() }), "https://api.openai.com/v1 or http://localhost:11434/v1", header: "Endpoint"),
            key,
            chat,
            picture,
            Ui.Button("Show available models", async () =>
            {
                var models = await new ModelCatalog().ListAsync(services.Settings.Ai);
                await Ask.ShowAsync("Models", Ui.Scroll(Ui.Column(2, models.Select(m => Ui.Ghost(Ui.Text(m), () =>
                {
                    chat.Text = m;
                    Toaster.Say($"{m} is now the chat model.");
                }, m)))).At(width: 420, height: 420), null, "Close");
            }, Glyph.Search).Align(HorizontalAlignment.Left));
    }
}
