using Waygate.App.Controls.Painting;
using Windows.UI;

namespace Waygate.App.Theming;

public static class ThemeService
{
    // Standard control resources that take their color from the theme, so stock controls match without own templates.
    private static readonly Dictionary<string, string[]> Replaced = new()
    {
        ["TextBrush"] =
        [
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused", "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed",
            "ComboBoxForeground", "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundSelected", "CheckBoxForegroundUnchecked", "CheckBoxForegroundChecked",
            "CheckBoxForegroundUncheckedPointerOver", "CheckBoxForegroundCheckedPointerOver", "ContentDialogForeground", "ToggleButtonForeground", "ToggleButtonForegroundPointerOver", "TextFillColorPrimaryBrush",
        ],
        ["TextSoftBrush"] = ["TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused", "TextFillColorSecondaryBrush", "ComboBoxDropDownGlyphForeground", "ComboBoxPlaceHolderForeground"],
        ["StageDeepBrush"] = ["TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "ComboBoxBackground", "ComboBoxBackgroundPointerOver"],
        ["PanelRaisedBrush"] =
        [
            "ButtonBackground", "ComboBoxDropDownBackground", "FlyoutPresenterBackground", "MenuFlyoutPresenterBackground", "ToolTipBackground", "ToolTipBackgroundBrush", "ToggleButtonBackground", "ContentDialogBackground",
            "ContentDialogTopOverlay", "AutoSuggestBoxSuggestionsListBackground",
        ],
        ["LineBrush"] =
        [
            "ButtonBackgroundPointerOver", "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "ComboBoxBorderBrush", "ComboBoxBorderBrushPointerOver",
            "ComboBoxItemBackgroundPointerOver", "FlyoutBorderThemeBrush", "MenuFlyoutPresenterBorderBrush", "ToolTipBorderBrush", "ToggleButtonBackgroundPointerOver", "ContentDialogBorderBrush", "ContentDialogSeparatorBorderBrush",
            "ToggleSwitchStrokeOff", "ToggleSwitchStrokeOffPointerOver", "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed",
        ],
        ["AccentSoftBrush"] = ["ButtonBackgroundPressed", "ComboBoxItemBackgroundSelected", "ComboBoxItemBackgroundSelectedPointerOver", "TextControlSelectionHighlightColor"],
        ["AccentBrush"] =
        [
            "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed", "TextControlBorderBrushFocused", "ComboBoxBorderBrushPressed", "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver",
            "ToggleSwitchFillOnPressed", "ToggleSwitchStrokeOn", "ToggleSwitchStrokeOnPointerOver", "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundStrokeChecked",
            "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed", "SliderThumbBackground", "SliderThumbBackgroundPointerOver",
            "SliderThumbBackgroundPressed", "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed", "HyperlinkForeground", "HyperlinkForegroundPointerOver", "HyperlinkForegroundPressed",
            "ProgressRingForegroundThemeBrush", "ComboBoxItemPillFillBrush",
        ],
        ["OnAccentBrush"] =
        [
            "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed", "CheckBoxCheckGlyphForegroundChecked", "CheckBoxCheckGlyphForegroundCheckedPointerOver", "ToggleSwitchKnobFillOn",
            "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed", "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed",
        ],
    };

    private static readonly Dictionary<string, SolidColorBrush> Brushes = [];

    public static event EventHandler? Changed;

    public static ThemePalette Current { get; private set; } = ThemePalette.All[0];

    private static bool IsApplied { get; set; }

    public static void Prepare(ResourceDictionary resources)
    {
        foreach (var key in new[] { "StageBrush", "StageDeepBrush", "PanelBrush", "PanelRaisedBrush", "LineBrush", "TextBrush", "TextSoftBrush", "AccentBrush", "AccentSoftBrush", "OnAccentBrush", "DangerBrush", "SuccessBrush", "SecretBrush" })
        {
            var brush = new SolidColorBrush();
            Brushes[key] = brush;
            resources[key] = brush;
            foreach (var name in Replaced.GetValueOrDefault(key, []))
            {
                resources[name] = brush;
            }
        }
    }

    // The brushes are shared instances, so changing their color restyles every open screen at once.
    public static void Apply(ThemePalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (palette == Current && IsApplied)
        {
            return;
        }

        IsApplied = true;
        Current = palette;
        Paint("StageBrush", palette.Stage);
        Paint("StageDeepBrush", palette.StageDeep);
        Paint("PanelBrush", palette.Panel);
        Paint("PanelRaisedBrush", palette.PanelRaised);
        Paint("LineBrush", palette.Line);
        Paint("TextBrush", palette.Text);
        Paint("TextSoftBrush", palette.TextSoft);
        Paint("AccentBrush", palette.Accent);
        Paint("AccentSoftBrush", palette.AccentSoft);
        Paint("OnAccentBrush", palette.OnAccent);
        Paint("DangerBrush", palette.Danger);
        Paint("SuccessBrush", palette.Success);
        Paint("SecretBrush", palette.Secret);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static Color ToColor(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var color = Tone.Of(hex).ToColor();
        return Color.FromArgb(255, color.Red, color.Green, color.Blue);
    }

    public static SolidColorBrush Brush(string key) => Brushes[key];

    private static void Paint(string key, string hex) => Brush(key).Color = ToColor(hex);
}
