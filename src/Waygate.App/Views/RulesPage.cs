using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public sealed partial class RulesPage : UserControl
{
    private const int Shown = 150;

    private readonly GameContext game;
    private readonly List<(string Kind, string Name, string Text)> topics;
    private readonly ContentControl list = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
    private readonly ContentControl detail = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
    private string search = string.Empty;
    private string? kind;

    public RulesPage(GameContext game)
    {
        this.game = game;
        this.topics = this.BuildTopics();
        var kinds = this.topics.Select(t => t.Kind).Distinct().ToList();
        this.kind = kinds.FirstOrDefault();
        var tools = Ui.Column(8, Ui.Input(string.Empty, t =>
        {
            this.search = t.Trim();
            this.Fill();
        }, Tr("Search all rules")), Ui.Choice<string>(kinds, this.kind, k => k, k =>
        {
            this.kind = k;
            this.Fill();
        }).At(width: 256));
        this.Fill();
        this.detail.Content = Ui.Empty(Glyph.Rules, game.Pack.Name, game.Pack.Description);
        this.Content = Ui.Columns("290,*", 0, new Border { Child = Ui.Rows("Auto,*", 10, tools, this.list), Padding = new Thickness(16), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 1, 0) }, this.detail);
    }

    private static string Join(params IEnumerable<string> parts) => string.Join("\n\n", parts.Where(p => p.Length > 0));

    private List<(string Kind, string Name, string Text)> BuildTopics()
    {
        var pack = this.game.Pack;
        return
        [
            .. pack.Chapters.Select(c => (Tr("How to play"), c.Name, c.Text)),
            .. pack.Conditions.Select(c => (Tr("Conditions"), c.Name, c.Text)),
            .. pack.Species.Select(s => (pack.Term("species", Tr("Species")), s.Name, Join([s.Text, Tr($"Size {s.Size}, speed {s.Speed}"), .. s.Features.Select(f => $"{f.Name}. {f.Text}")]))),
            .. pack.Classes.Select(c => (pack.Term("class", Tr("Classes")), c.Name, Join([c.Text, Tr($"Hit die d{c.HitDie}"), c.ProficiencyText, c.EquipmentText, .. c.Features.OrderBy(f => f.Level).Select(f => Tr($"Level {f.Level}: {f.Name}. {f.Text}")), .. c.Subclasses.Select(s => $"{c.SubclassTerm}: {s.Name}\n{s.Text}")]))),
            .. pack.Backgrounds.Select(b => (Tr("Backgrounds"), b.Name, Join([b.Text, b.EquipmentText, .. b.Features.Select(f => $"{f.Name}. {f.Text}")]))),
            .. pack.Feats.Select(f => (Tr("Feats"), f.Name, Join(f.Prerequisite, f.Text))),
            .. pack.Powers.Select(p => (pack.Term("power", Tr("Powers")), p.Name, Join(p.Category, p.Text))),
            .. pack.Spells.OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.CurrentCulture).Select(s => (Tr("Spells"), s.Name, Join(s.Level == 0 ? Tr($"Cantrip, {s.School}") : Tr($"Level {s.Level}, {s.School}"), $"{s.CastingTime} · {s.Range} · {s.Duration} · {s.Components}", s.Text))),
            .. pack.Items.Select(i => (Tr("Items"), i.Name, Join($"{i.Category} {i.Cost}".Trim(), i.Weapon is { } w ? $"{w.Damage} {w.DamageType}" : string.Empty, i.Text))),
            .. this.game.IsDungeonMaster ? pack.Creatures.Select(c => (Tr("Creatures"), c.Name, CreaturePicker.Describe(c))) : [],
        ];
    }

    private void Fill()
    {
        var found = this.topics.Where(t => this.search.Length > 0
            ? t.Name.Contains(this.search, StringComparison.CurrentCultureIgnoreCase) || t.Text.Contains(this.search, StringComparison.CurrentCultureIgnoreCase)
            : t.Kind == this.kind).OrderBy(t => this.search.Length > 0 && !t.Name.Contains(this.search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        this.list.Content = Ui.Scroll(Ui.Column(1, found.Take(Shown).Select(t => Ui.Ghost(this.search.Length > 0 ? Ui.Columns("*,Auto", 6, Ui.Text(t.Name, wraps: false), Ui.Soft(t.Kind, 11)) : Ui.Text(t.Name, wraps: false), () => this.Read(t), t.Name).Align(HorizontalAlignment.Stretch))));
    }

    private void Read((string Kind, string Name, string Text) topic)
    {
        var column = Ui.Column(12, Ui.Chip(topic.Kind).Align(HorizontalAlignment.Left), Ui.Title(topic.Name), Prose.Of(topic.Text));
        column.MaxWidth = 720;
        column.HorizontalAlignment = HorizontalAlignment.Left;
        this.detail.Content = Ui.Scroll(column, 28);
    }
}
