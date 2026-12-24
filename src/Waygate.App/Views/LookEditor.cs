using System.Globalization;
using Waygate.App.Controls.Painting;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

// Everything changes the campaign at once, so the window itself is the preview.
public sealed partial class LookEditor : UserControl
{
    private const double Readable = 4.5;

    private readonly GameContext game;
    private readonly Draft<CampaignInfo> draft;

    public LookEditor(GameContext game, Draft<CampaignInfo> draft)
    {
        this.game = game;
        this.draft = draft;
        this.Content = new Live(game, () => LiveKey.Of(draft.Sync(), this.Info.Theme, this.Look.PictureId), this.Render);
    }

    private CampaignInfo Info => this.draft.Value;

    private CampaignLook Look => this.Info.Look ?? new CampaignLook { BasedOn = ThemePalette.Find(this.Info.Theme).Id };

    private static Border Swatch(ThemePalette palette) => new()
    {
        Width = 18,
        Height = 18,
        CornerRadius = new CornerRadius(9),
        Background = new SolidColorBrush(ThemeService.ToColor(palette.Panel)),
        BorderBrush = new SolidColorBrush(ThemeService.ToColor(palette.Accent)),
        BorderThickness = new Thickness(4),
    };

    private static double Contrast(string a, string b)
    {
        var (light, dark) = (Luminance(Tone.Of(a)), Luminance(Tone.Of(b)));
        return (Math.Max(light, dark) + 0.05) / (Math.Min(light, dark) + 0.05);
    }

    private static double Luminance(Tone tone) => (0.2126 * Linear(tone.R)) + (0.7152 * Linear(tone.G)) + (0.0722 * Linear(tone.B));

    private static double Linear(double value) => value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private void Change(Func<CampaignLook, CampaignLook> edit, bool rebuilds = false)
    {
        var start = this.Look;
        this.draft.Edit(i => i with { Theme = CampaignInfo.OwnTheme, Look = edit(i.Look ?? start) }, rebuilds);
    }

    private StackPanel Render()
    {
        var isOwn = this.Info.Theme == CampaignInfo.OwnTheme;
        var choices = ThemePalette.All.Select(p => Ui.Pick(Ui.Row(8, Swatch(p), Ui.Text(Tr(p.Name))), this.Info.Theme == p.Id, () => this.draft.Edit(i => i with { Theme = p.Id }, true), Tr(p.Name)));
        var own = Ui.Pick(Ui.Row(8, Ui.Icon(Glyph.Edit, 15, "AccentBrush"), Ui.Text(Tr("Own look"))), isOwn, () => this.Change(l => l, true), Tr("Own look"));
        return Ui.Column(12, Ui.Flow(8, [.. choices, own]), isOwn ? this.Own() : null, Ui.Soft(Tr("Everyone at the table sees the look you choose here."), 12));
    }

    private StackPanel Own()
    {
        var look = this.Look;
        var ticks = LookAnimation.All.Select(a => Ui.Tick(Tr(a), look.Animations.Contains(a), on => this.Change(l => l with { Animations = [.. LookAnimation.All.Where(k => k == a ? on : l.Animations.Contains(k))] })));
        var shade = new Slider { Minimum = 0, Maximum = 90, Value = look.Darkness * 100, Width = 260, HorizontalAlignment = HorizontalAlignment.Left, Header = Ui.Soft(Tr("Darken the picture"), 12) };
        shade.ValueChanged += (_, e) => this.Change(l => l with { Darkness = e.NewValue / 100 });
        return Ui.Column(14,
            Ui.Choice(ThemePalette.All, ThemePalette.Find(look.BasedOn), p => Tr(p.Name), p => this.Change(l => l with { BasedOn = p.Id }, true), Tr("Dice, effects and sounds like")),
            Ui.Label(Tr("Backdrop")),
            look.PictureId is { } id ? new PictureView(this.game, id).At(height: 150) : null,
            Ui.Flow(8,
                Ui.Button(Tr("Upload"), async () => this.Use(await PicturePicker.UploadAsync(this.game)), Glyph.Upload),
                Ui.Button(Tr("Choose"), async () => this.Use(await PicturePicker.ChooseAsync(this.game)), Glyph.Picture),
                Ui.Button(Tr("Paint with AI"), async () => this.Use(await PicturePicker.PaintAsync(this.game, Tr("A wide, calm landscape without people"))), Glyph.Star),
                look.PictureId is null ? null : Ui.Button(Tr("Without a picture"), () => this.Change(l => l with { PictureId = null }, true), Glyph.Clear)),
            look.PictureId is null ? null : shade,
            Ui.Label(Tr("What moves in the background")),
            Ui.Flow(14, ticks),
            Ui.Label(Tr("Colors")),
            this.Colors());
    }

    private void Use(string? pictureId)
    {
        if (pictureId is not null)
        {
            this.Change(l => l with { PictureId = pictureId }, true);
        }
    }

    private StackPanel Colors()
    {
        var warning = Ui.Text(string.Empty, 13, "DangerBrush");
        void Check()
        {
            var palette = ThemePalette.Of(this.Look);
            var isReadable = Contrast(palette.Text, palette.Panel) >= Readable && Contrast(palette.Text, palette.Stage) >= Readable;
            warning.Text = isReadable ? string.Empty : Tr("The text is hard to read on these colors.");
        }

        Button Well(string name, Func<ThemePalette, string> read, Func<CampaignLook, string, CampaignLook> write)
        {
            var color = ThemeService.ToColor(read(ThemePalette.Of(this.Look)));
            var dot = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(color), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1) };
            var button = Ui.Ghost(Ui.Row(8, dot, Ui.Text(name)), () => { }, name);
            var picker = new ColorPicker { Color = color, IsAlphaEnabled = false, IsMoreButtonVisible = false, IsColorChannelTextInputVisible = false };
            picker.ColorChanged += (_, e) =>
            {
                dot.Background = new SolidColorBrush(e.NewColor);
                var hex = string.Create(CultureInfo.InvariantCulture, $"#{e.NewColor.R:X2}{e.NewColor.G:X2}{e.NewColor.B:X2}");
                this.Change(l => write(l, hex));
                Check();
            };
            button.Flyout = new Flyout { Content = picker };
            return button;
        }

        Check();
        return Ui.Column(8,
            Ui.Flow(6,
                Well(Tr("Backdrop"), p => p.Stage, (l, c) => l with { Background = c }),
                Well(Tr("Panels"), p => p.Panel, (l, c) => l with { Panel = c }),
                Well(Tr("Text"), p => p.Text, (l, c) => l with { Text = c }),
                Well(Tr("Accent"), p => p.Accent, (l, c) => l with { Accent = c }),
                Well(Tr("Danger"), p => p.Danger, (l, c) => l with { Danger = c }),
                Well(Tr("Success"), p => p.Success, (l, c) => l with { Success = c })),
            warning,
            Ui.Link(Tr("Back to the usual colors"), () => this.Change(l => l with { Background = null, Panel = null, Text = null, Accent = null, Danger = null, Success = null }, true)).Align(HorizontalAlignment.Left));
    }
}
