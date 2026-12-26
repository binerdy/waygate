using System.Globalization;
using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Dice;
using Waygate.Core.Localization;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.LocalAi;
using Waygate.Infrastructure.Hosting;

namespace Waygate.App.Views;

public static class SettingsView
{
    private static readonly string[] Languages = [string.Empty, .. Wording.Languages];

    public static async Task ShowAsync(AppServices services)
    {
        bool isOutdated;
        do
        {
            isOutdated = false;
            var form = Ui.Scroll(Build(services, null).Margin(0, 0, 18)).At(width: Math.Clamp((Ask.Root?.Size.Width ?? 710) - 50, 320, 660), height: 560);
            var dialog = Ask.Dialog(Tr("Settings"), form, null, Tr("Done"));
            void Reopen(object? sender, EventArgs e)
            {
                isOutdated = true;
                dialog.Hide();
            }

            Words.Changed += Reopen;
            await dialog.ShowAsync();
            Words.Changed -= Reopen;
        }
        while (isOutdated);
    }

    public static StackPanel Build(AppServices services, GameContext? game)
    {
        var looks = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        void Refresh() => looks.Content = Looks(services, game, Refresh);
        Refresh();
        return Ui.Column(18,
            Ui.Section(Tr("Language"), Speech(services)),
            Ui.Section(Tr("Look and sound"), looks),
            Ui.Section(Tr("Your dice"), DicePicker(services, game)),
            Ui.Section(Tr("AI"), AiPart(services)),
            Ui.Soft(Tr($"Waygate {AppVersion.Current}"), 12));
    }

    private static string NameOfLanguage(string language) => language.Length == 0 ? Tr("Like this computer") : Words.Culture.TextInfo.ToTitleCase(CultureInfo.GetCultureInfo(language).NativeName);

    private static StackPanel Speech(AppServices services) => Ui.Column(8,
        Ui.Choice(Languages, services.Settings.Language, NameOfLanguage, async language =>
        {
            await services.ChangeAsync(s => s with { Language = language });
            Words.Use(language);
        }).At(width: 270),
        Ui.Soft(Tr("Rule texts and what your group writes stay in their own language."), 12));

    private static StackPanel Looks(AppServices services, GameContext? game, Action refresh)
    {
        var settings = services.Settings;
        var title = game is null ? Ui.Label(Tr("Look of the start page")) : null;
        var themes = Ui.Flow(8, ThemePalette.All.Select(p => Ui.Pick(Ui.Row(8, Swatch(p), Ui.Text(Tr(p.Name))), p.Id == ThemeService.Current.Id, async () =>
            {
                await services.ChangeAsync(s => s with { ThemeId = p.Id });
                ThemeService.Apply(p);
                refresh();
            }, Tr(p.Name))));
        return Ui.Column(12, title, game is null ? themes : null, Ui.Toggle(Tr("Sounds"), settings.HasSound, on => _ = services.ChangeAsync(s => s with { HasSound = on })));
    }

    private static Border Swatch(ThemePalette palette) => new()
    {
        Width = 18,
        Height = 18,
        CornerRadius = new CornerRadius(9),
        Background = new SolidColorBrush(ThemeService.ToColor(palette.Panel)),
        BorderBrush = new SolidColorBrush(ThemeService.ToColor(palette.Accent)),
        BorderThickness = new Thickness(4),
    };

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
        Ui.Column(4, new DiePreview { Sides = 20, SkinId = skin.Id, Width = 84, Height = 84 }, Center(Ui.Text(Tr(skin.Name), 13)), Center(Ui.Soft(Tr(ThemePalette.Find(skin.Theme).Name), 11))),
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
        Tr(skin.Name))));

    private static TextBlock Center(TextBlock block) => block.Align(HorizontalAlignment.Center);

    private static StackPanel AiPart(AppServices services)
    {
        var form = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        LocalAiCard? local = null;
        void Refresh() => form.Content = Ui.Column(12,
            Ui.Soft(Tr("You can also use any OpenAI-compatible service, for texts, for pictures or for both. The key stays on this machine, encrypted for your account where the system supports it.")),
            services.Settings.Ai.IsLocal(LocalUse.Texts) ? FromThisComputer(LocalUse.Texts) : TextService(services),
            services.Settings.Ai.IsLocal(LocalUse.Pictures) ? FromThisComputer(LocalUse.Pictures) : PictureService(services));
        Refresh();
        local = new LocalAiCard(services, Refresh);
        return Ui.Column(16, local, form);

        Grid FromThisComputer(LocalUse use) => Ui.Columns("*,Auto", 8,
            Ui.Text(use == LocalUse.Texts ? Tr("Texts come from the AI on this computer.") : Tr("Pictures come from the AI on this computer.")),
            Ui.Button(Tr("Use another service"), async () =>
            {
                await services.ChangeAsync(s => s with { Ai = s.Ai.WithoutLocal(use) });
                Refresh();
                local?.Refresh();
            }));
    }

    private static void Change(AppServices services, Func<AiSettings, AiSettings> edit) => _ = services.ChangeAsync(s => s with { Ai = edit(s.Ai) });

    private static StackPanel TextService(AppServices services)
    {
        var ai = services.Settings.Ai;
        var key = new PasswordBox { Password = ai.ApiKey, PlaceholderText = Tr("Empty for a local model"), Header = Ui.Soft(Tr("API key"), 12), CornerRadius = new CornerRadius(8) };
        key.PasswordChanged += (_, _) => Change(services, a => a with { ApiKey = key.Password });
        var model = Ui.Input(ai.ChatModel, t => Change(services, a => a with { ChatModel = t.Trim() }), Tr("Model for texts"), header: Tr("Chat model"));
        return Ui.Column(12,
            Ui.Input(ai.Endpoint, t => Change(services, a => a with { Endpoint = t.Trim() }), "https://api.openai.com/v1, http://localhost:11434/v1", header: Tr("Endpoint")),
            key,
            WithSearch(services, model, Tr("Choose the chat model"), a => a));
    }

    private static StackPanel PictureService(AppServices services)
    {
        var ai = services.Settings.Ai;
        var hasLocalTexts = ai.IsLocal(LocalUse.Texts);
        var endpoint = Ui.Input(ai.PictureEndpoint, t => Change(services, a => a with { PictureEndpoint = t.Trim() }), hasLocalTexts ? "https://api.openai.com/v1" : Tr("Empty for the same service as above"), header: Tr("Endpoint for pictures"));
        var gemini = Ui.Button("Google Gemini", () => endpoint.Text = AiEndpoint.Gemini);
        gemini.VerticalAlignment = VerticalAlignment.Bottom;
        var key = new PasswordBox { Password = ai.PictureApiKey, PlaceholderText = Tr("Only for a service of its own"), Header = Ui.Soft(Tr("API key for pictures"), 12), CornerRadius = new CornerRadius(8) };
        key.PasswordChanged += (_, _) => Change(services, a => a with { PictureApiKey = key.Password });
        var model = Ui.Input(ai.PictureModel, t => Change(services, a => a with { PictureModel = t.Trim() }), Tr("Optional"), header: Tr("Picture model"));
        return Ui.Column(12,
            hasLocalTexts ? null : Ui.Soft(Tr("Pictures can come from another provider with a key of its own. The key above is never sent there.")),
            Ui.Columns("*,Auto", 8, endpoint, gemini),
            key,
            WithSearch(services, model, Tr("Choose the picture model"), a => a.ForPictures));
    }

    private static Grid WithSearch(AppServices services, TextBox box, string title, Func<AiSettings, AiSettings> service)
    {
        var search = Ui.Button(Tr("Choose…"), async () =>
        {
            var models = await new ModelCatalog().ListAsync(service(services.Settings.Ai));
            if (await Ask.ChooseAsync(title, models, box.Text, Tr("No model found.")) is { } model)
            {
                box.Text = model;
            }
        }, Glyph.Search);
        search.VerticalAlignment = VerticalAlignment.Bottom;
        return Ui.Columns("*,Auto", 8, box, search);
    }
}
