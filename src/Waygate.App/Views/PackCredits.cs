using System.Text.RegularExpressions;
using Microsoft.UI.Xaml.Documents;
using Waygate.App.Toolkit;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public static partial class PackCredits
{
    public static StackPanel Build(RulePack pack) => Ui.Column(4, Ui.Label(Tr("Who made these rules")), Words(pack.Attribution));

    private static TextBlock Words(string text)
    {
        var block = Ui.Soft(string.Empty, 12);
        block.IsTextSelectionEnabled = true;
        var position = 0;
        foreach (var match in Address().Matches(text).Cast<Match>())
        {
            block.Inlines.Add(new Run { Text = text[position..match.Index] });
            position = match.Index + match.Length;
            var link = new Hyperlink { Foreground = Ui.Brush("AccentBrush"), UnderlineStyle = UnderlineStyle.None };
            link.Inlines.Add(new Run { Text = match.Value });
            if (Uri.TryCreate(match.Value, UriKind.Absolute, out var address))
            {
                link.NavigateUri = address;
            }

            block.Inlines.Add(link);
        }

        block.Inlines.Add(new Run { Text = text[position..] });
        return block;
    }

    [GeneratedRegex(@"https://[^\s,;)]*[^\s,;).]")]
    private static partial Regex Address();
}
