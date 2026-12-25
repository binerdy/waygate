using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// A text box that suggests entries as soon as somebody types @.
public sealed partial class ReferenceBox : UserControl
{
    private readonly GameContext game;
    private readonly Action<string> changed;
    private readonly Dictionary<string, string> known;
    private readonly TextBox box;
    private readonly ContentControl suggestions = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false, Visibility = Visibility.Collapsed };

    public ReferenceBox(GameContext game, string text, Action<string> changed, string placeholder = "", double minHeight = 84)
    {
        this.game = game;
        this.changed = changed;
        this.known = ReferenceText.NamesIn(text).ToDictionary();
        this.box = Ui.Input(ReferenceText.ToEditable(text), this.OnTyped, placeholder, true);
        this.box.MinHeight = minHeight;
        this.box.SelectionChanged += (_, _) => this.Suggest();
        this.Content = Ui.Column(4, this.box, this.suggestions);
    }

    public void Clear() => this.box.Text = string.Empty;

    [GeneratedRegex(@"@(?<query>[^\[\]\r\n@]{0,40})$")]
    private static partial Regex Typing();

    private static bool SameName(string left, string right) => Words.Culture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase) == 0;

    private void OnTyped(string text) => this.changed(ReferenceText.FromEditable(text, this.IdFor));

    private string? IdFor(string name) => this.known.GetValueOrDefault(name) ?? this.Targets().Where(t => SameName(t.Name, name)).Select(t => t.Id).FirstOrDefault();

    private IEnumerable<(string Id, string Name, string Kind)> Targets() =>
        this.game.State.All<CatalogEntry>().Select(e => (e.Id, e.Name, e.Kind)).Concat(this.game.Heroes.Select(h => (h.Id, h.Name, EntryKind.Hero)))
            .Concat(this.game.State.All<Note>().Where(n => n.Title.Length > 0 && (!this.game.IsDungeonMaster || n.CharacterId is null)).Select(n => (n.Id, n.Title, EntryKind.Note)));

    private void Suggest()
    {
        var caret = Math.Min(this.box.SelectionStart, this.box.Text.Length);
        var match = Typing().Match(this.box.Text[..caret]);
        if (!match.Success)
        {
            this.suggestions.Visibility = Visibility.Collapsed;
            return;
        }

        var query = match.Groups["query"].Value;
        var found = this.Targets().Where(t => t.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).OrderBy(t => !t.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase)).ThenBy(t => t.Name, Words.Order).Take(6).ToList();
        var lines = found.Select(t => Ui.Ghost(Ui.Columns("*,Auto", 8, Ui.Text(t.Name), Ui.Soft(Tr(t.Kind), 11)), () => this.Insert(match.Index, caret, t.Name, t.Id), t.Name)).ToList();
        if (this.game.IsDungeonMaster && query.Trim().Length > 1 && !found.Exists(t => SameName(t.Name, query.Trim())))
        {
            lines.AddRange(new[] { EntryKind.Person, EntryKind.Location, EntryKind.Item }.Select(kind => Ui.Ghost(Ui.Text(Tr($"New {Words.Inline(kind)} \"{query.Trim()}\""), 13, "AccentBrush"), async () =>
            {
                var entry = new CatalogEntry { Kind = kind, Name = query.Trim() };
                await this.game.SendAsync(new PutDocument(entry, $"Add {entry.Name}"));
                this.Insert(match.Index, caret, entry.Name, entry.Id);
            }, Tr($"New {kind}"))));
        }

        if (!this.game.IsDungeonMaster && this.game.Hero is not null && query.Trim().Length > 1 && !found.Exists(t => SameName(t.Name, query.Trim())))
        {
            var title = query.Trim();
            lines.Add(Ui.Ghost(Ui.Text(Tr($"New note about \"{title}\""), 13, "AccentBrush"), async () =>
            {
                if (await NotesView.AddAsync(this.game, title, string.Empty) is { } note)
                {
                    this.Insert(match.Index, caret, title, note.Id);
                }
            }, Tr("New note")));
        }

        this.suggestions.Content = Ui.Card(Ui.Column(0, lines), 4, "PanelRaisedBrush");
        this.suggestions.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Insert(int start, int end, string name, string id)
    {
        var shown = name.Replace('[', '(').Replace(']', ')');
        this.known[shown] = id;
        var text = this.box.Text;
        this.box.Text = $"{text[..start]}@[{shown}]{text[Math.Min(end, text.Length)..]}";
        this.box.SelectionStart = start + shown.Length + 3;
        this.suggestions.Visibility = Visibility.Collapsed;
        this.box.Focus(FocusState.Programmatic);
    }
}
