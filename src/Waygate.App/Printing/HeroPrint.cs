using System.Globalization;
using SkiaSharp;
using Waygate.App.Toolkit;
using Waygate.App.Views;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.App.Printing;

// A sheet to play with at a real table: the first page holds what is needed all the time, the others what is looked up.
internal sealed class HeroPrint
{
    private const float LeftWidth = 168;
    private const float Side = 74;
    private const float Middle = Paper.Margin + LeftWidth + 18;

    private readonly Paper paper;
    private readonly CharacterSheet sheet;
    private readonly PrintedHero printed;

    private HeroPrint(Paper paper, PrintedHero printed)
    {
        this.paper = paper;
        this.printed = printed;
        this.sheet = printed.Sheet;
    }

    private Character Hero => this.sheet.Character;

    public static byte[] Create(string title, IReadOnlyList<PrintedHero> heroes)
    {
        using var paper = new Paper(title);
        foreach (var hero in heroes)
        {
            var print = new HeroPrint(paper, hero);
            paper.Start(hero.Sheet.Character.Name);
            print.Front();
            paper.NextPage();
            print.Details();
        }

        return paper.Finish();
    }

    private static string Plain(string text) => ReferenceText.ToPlainText(text);

    private static string Facts(Spell spell) => string.Join(" · ", new[]
    {
        spell.CastingTime, spell.Range, spell.Duration, spell.Components, spell.NeedsConcentration && !spell.Duration.Contains("Concentration", StringComparison.OrdinalIgnoreCase) ? Tr("Concentration") : string.Empty, spell.IsRitual ? Tr("Ritual") : string.Empty,
    }.Where(t => t.Length > 0));

    private static bool IsForTheTable(ActionDefinition action) =>
        action.Trigger is null && (action.IsSpell ? action.SpellLevel == 0 && (action.IsAttack || action.Damage.Count > 0) : action.IsAttack);

    private void Front()
    {
        var top = this.Header();
        var y = this.Abilities(top);
        this.Skills(y);
        y = this.Numbers(top);
        y = this.Health(y);
        y = this.Attacks(y);
        this.Tracking(y);
    }

    // Skia crashes when a PDF page gets a picture that is still encoded, so it is painted first.
    private SKImage? Portrait()
    {
        const int Pixels = 320;
        using var picture = this.printed.Portrait.IsEmpty ? null : SKImage.FromEncodedData(this.printed.Portrait.Span);
        if (picture is null)
        {
            return null;
        }

        using var surface = SKSurface.Create(new SKImageInfo(Pixels, Pixels));
        var side = Math.Min(picture.Width, picture.Height);
        var source = SKRect.Create((picture.Width - side) / 2f, (picture.Height - side) / 4f, side, side);
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.DrawImage(picture, source, SKRect.Create(Pixels, Pixels), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    private float Header()
    {
        var tall = this.printed.Portrait.IsEmpty ? 60f : Side;
        var canvas = this.paper.Canvas;
        var right = this.paper.Right;
        if (this.Portrait() is { } portrait)
        {
            using (portrait)
            {
                var target = SKRect.Create(right - Side, Paper.Margin, Side, Side);
                canvas.Save();
                using var frame = new SKRoundRect(target, 6);
                canvas.ClipRoundRect(frame, antialias: true);
                canvas.DrawImage(portrait, target, new SKSamplingOptions(SKFilterMode.Linear));
                canvas.Restore();
            }

            right -= Side + 12;
        }

        var name = new PrintStyle(24, true);
        PrintText.Draw(canvas, PrintText.Shorten(this.Hero.Name, name, right - Paper.Margin), Paper.Margin, Paper.Margin + 24, name);
        var origin = Tr($"Level {this.Hero.Level} {this.sheet.Species?.Name} {this.sheet.Class?.Name}").Trim();
        var about = string.Join(" · ", new[] { origin, this.sheet.Subclass?.Name, this.sheet.Background?.Name }.Where(t => !string.IsNullOrWhiteSpace(t)));
        var plain = new PrintStyle(10);
        PrintText.Draw(canvas, PrintText.Shorten(about, plain, right - Paper.Margin), Paper.Margin, Paper.Margin + 42, plain);
        if (this.printed.Player.Length > 0)
        {
            PrintText.Draw(canvas, Tr($"Played by {this.printed.Player}"), Paper.Margin, Paper.Margin + 57, PrintStyle.Small);
        }

        this.paper.Rule(Paper.Margin, this.paper.Right, Paper.Margin + tall + 10, 1.2f, PrintText.Accent);
        return Paper.Margin + tall + 22;
    }

    private float Abilities(float top)
    {
        const float Tall = 62;
        var wide = (LeftWidth - 8) / 2;
        foreach (var (ability, i) in Enum.GetValues<Ability>().Select((a, i) => (a, i)))
        {
            var (row, place) = Math.DivRem(i, 2);
            var area = SKRect.Create(Paper.Margin + (place * (wide + 8)), top + (row * (Tall + 6)), wide, Tall);
            this.paper.Box(area);
            this.paper.Centered(PrintText.Shorten(Tr(ability), PrintStyle.Label, wide - 6), area.MidX, area.Top + 11, PrintStyle.Label);
            this.paper.Centered(Ui.WithSign(this.sheet.Abilities.Modifier(ability)), area.MidX, area.Top + 34, new PrintStyle(21, true));
            this.paper.Centered(this.sheet.Abilities[ability].ToString(CultureInfo.InvariantCulture), area.MidX, area.Top + 45, new PrintStyle(8.5f));
            this.paper.Centered(Tr($"save {Ui.WithSign(this.sheet.SaveBonus(ability))}"), area.MidX, area.Top + 56, PrintStyle.Small);
        }

        return top + (3 * (Tall + 6)) + 8;
    }

    private void Skills(float top)
    {
        var y = this.Heading(Tr("Skills"), Paper.Margin, LeftWidth, top);
        foreach (var skill in this.sheet.Skills.OrderBy(s => Tr(s.Name), Words.Order))
        {
            y += 14.5f;
            this.paper.Dot(Paper.Margin + 4, y - 3, 2.8f, skill.IsProficient);
            if (skill.IsExpert)
            {
                this.paper.Dot(Paper.Margin + 4, y - 3, 4.6f, false);
            }

            var style = skill.IsProficient ? PrintStyle.Strong : PrintStyle.Body;
            PrintText.Draw(this.paper.Canvas, PrintText.Shorten(Tr(skill.Name), style, LeftWidth - 44), Paper.Margin + 14, y, style);
            var bonus = Ui.WithSign(skill.Bonus);
            PrintText.Draw(this.paper.Canvas, bonus, Paper.Margin + LeftWidth - PrintText.Measure(bonus, PrintStyle.Strong), y, PrintStyle.Strong);
        }

        PrintText.Draw(this.paper.Canvas, Tr($"Passive perception {this.sheet.PassivePerception}"), Paper.Margin, y + 18, PrintStyle.Strong);
    }

    private float Numbers(float top)
    {
        const float Tall = 46;
        (string Name, string Value)[] tiles =
        [
            (Tr("Armor class"), this.sheet.ArmorClass.ToString(CultureInfo.InvariantCulture)),
            (Tr("Initiative"), Ui.WithSign(this.sheet.Initiative)),
            (Tr("Speed"), Tr($"{this.sheet.Speed} ft")),
            (Tr("Proficiency bonus"), Ui.WithSign(this.sheet.Proficiency)),
        ];
        var wide = (this.paper.Right - Middle - (6 * (tiles.Length - 1))) / tiles.Length;
        foreach (var (tile, i) in tiles.Select((t, i) => (t, i)))
        {
            var area = SKRect.Create(Middle + (i * (wide + 6)), top, wide, Tall);
            this.paper.Box(area);
            this.paper.Centered(tile.Value, area.MidX, area.Top + 25, new PrintStyle(17, true));
            this.paper.Centered(PrintText.Shorten(tile.Name, PrintStyle.Label, wide - 6), area.MidX, area.Top + 38, PrintStyle.Label);
        }

        return top + Tall + 8;
    }

    private float Health(float top)
    {
        const float Tall = 58;
        var wide = (this.paper.Right - Middle - 12) / 3;
        var most = Field(0, Tr("Hit points at most"));
        this.paper.Centered(this.sheet.MaxHitPoints.ToString(CultureInfo.InvariantCulture), most.MidX, most.Top + 40, new PrintStyle(21, true));
        var now = Field(1, Tr("Hit points now"));
        if (this.Hero.HitPoints != this.sheet.MaxHitPoints && this.Hero.IsSettled)
        {
            PrintText.Draw(this.paper.Canvas, Tr($"when printed: {this.Hero.HitPoints}"), now.Left + 6, now.Bottom - 5, PrintStyle.Small);
        }

        Field(2, Tr("Temporary"));
        var y = top + Tall + 15;
        var x = PrintText.Draw(this.paper.Canvas, Tr($"Hit dice d{this.sheet.Class?.HitDie ?? 8}"), Middle, y, PrintStyle.Strong) + 9;
        for (var i = 0; i < this.Hero.Level; i++)
        {
            var (row, place) = Math.DivRem(i, 10);
            this.paper.Dot(x + (place * 10), y - 3 + (row * 10), 3.6f, i < this.Hero.HitDiceUsed);
        }

        var saves = Middle + (2 * (wide + 6)) - 40;
        this.Three(Tr("Death saves: successes"), saves, y);
        this.Three(Tr("Death saves: failures"), saves, y + 12);
        return y + 22;

        SKRect Field(int column, string name)
        {
            var area = SKRect.Create(Middle + (column * (wide + 6)), top, wide, Tall);
            this.paper.Box(area);
            PrintText.Draw(this.paper.Canvas, PrintText.Shorten(name, PrintStyle.Label, wide - 10), area.Left + 6, area.Top + 11, PrintStyle.Label);
            return area;
        }
    }

    private void Three(string name, float x, float y)
    {
        const float Dots = 34;
        PrintText.Draw(this.paper.Canvas, PrintText.Shorten(name, PrintStyle.Small, this.paper.Right - x - Dots - 4), x, y, PrintStyle.Small);
        for (var i = 0; i < 3; i++)
        {
            this.paper.Dot(this.paper.Right - Dots + 8 + (i * 11), y - 2.5f, 3.6f, false);
        }
    }

    private float Attacks(float top)
    {
        const int Most = 8;
        var y = this.Heading(Tr("Attacks"), Middle, this.paper.Right - Middle, top);
        var attacks = this.sheet.Actions.Where(IsForTheTable).DistinctBy(a => (a.Name, ActionListEditor.Summarize(a))).Take(Most);
        foreach (var attack in attacks)
        {
            y += 15;
            var name = PrintText.Shorten(attack.Name, PrintStyle.Strong, 118);
            PrintText.Draw(this.paper.Canvas, name, Middle, y, PrintStyle.Strong);
            var facts = PrintText.Shorten(ActionListEditor.Summarize(attack), PrintStyle.Body, this.paper.Right - Middle - 124);
            PrintText.Draw(this.paper.Canvas, facts, Middle + 124, y, PrintStyle.Body);
            this.paper.Rule(Middle, this.paper.Right, y + 4.5f, 0.4f);
        }

        return y + 16;
    }

    private void Tracking(float top)
    {
        var flow = new ColumnFlow(this.paper, 1, Middle, top);
        if (this.sheet.Slots.Count + this.sheet.Resources.Count > 0)
        {
            flow.Section(Tr("Slots and resources"));
            if (this.sheet.Class?.SpellAbility is not null)
            {
                flow.Lines([new PrintPart(Tr($"Spell attack {Ui.WithSign(this.sheet.SpellAttack)} · save difficulty {this.sheet.SpellSaveDc}"), PrintStyle.Body)]);
                flow.Space(3);
            }

            foreach (var slot in this.sheet.Slots)
            {
                flow.Circles(Tr($"Level {slot.Level}"), slot.Maximum, slot.Used, string.Empty);
            }

            foreach (var resource in this.sheet.Resources)
            {
                if (resource.Maximum > 40)
                {
                    flow.Lines([new PrintPart($"{resource.Name}: ", PrintStyle.Strong), new PrintPart($"______ / {resource.Maximum}", PrintStyle.Body)]);
                }
                else
                {
                    flow.Circles(resource.Name, resource.Maximum, resource.Used, resource.Recovery == RestKind.ShortRest ? Tr("Short rest") : Tr("Long rest"));
                }
            }
        }

        if (this.Hero.Conditions.Count + this.sheet.Resistances.Count > 0)
        {
            flow.Section(Tr("Conditions and resistances"));
            flow.Text(string.Join(", ", this.Hero.Conditions.Select(id => Tr(this.sheet.Pack.Conditions.FirstOrDefault(c => c.Id == id)?.Name ?? id))));
            flow.Text(this.sheet.Resistances.Count > 0 ? Tr($"Resists {string.Join(", ", this.sheet.Resistances.Select(Tr))}") : string.Empty);
        }

        flow.Section(Tr("Notes"));
        flow.BlankLines();
    }

    private void Details()
    {
        var flow = new ColumnFlow(this.paper, 2, Paper.Margin, Paper.Margin);
        flow.Section(Tr("Belongings"));
        foreach (var item in this.Hero.Inventory)
        {
            var amount = item.Quantity == 1 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{item.Quantity} × ");
            flow.Lines([new PrintPart($"{amount}{Plain(item.Name)}", item.IsEquipped ? PrintStyle.Strong : PrintStyle.Body), new PrintPart(item.Notes.Length > 0 ? $"  {Plain(item.Notes)}" : string.Empty, PrintStyle.Small)]);
        }

        flow.Space(3);
        flow.Lines([new PrintPart(Tr($"{this.Hero.Gold} gold"), PrintStyle.Strong)]);
        if (this.sheet.Features.Count > 0 || this.Hero.ExtraActions.Count > 0)
        {
            this.Features(flow);
        }

        this.Spells(flow);
        this.Story(flow);
    }

    private void Features(ColumnFlow flow)
    {
        flow.Section(Tr("Features"));
        if (this.sheet.Class is { ProficiencyText.Length: > 0 } known)
        {
            flow.Text(known.ProficiencyText);
            flow.Space(5);
        }

        foreach (var feature in this.sheet.Features.DistinctBy(f => (f.Name, f.Text)))
        {
            flow.Entry(feature.Name, string.Empty, Plain(feature.Text));
        }

        foreach (var gift in this.Hero.ExtraActions)
        {
            flow.Entry(gift.Name, ActionListEditor.Summarize(gift), Plain(gift.Text));
        }
    }

    private void Spells(ColumnFlow flow)
    {
        var spells = this.Hero.SpellIds.Select(this.sheet.Pack.FindSpell).OfType<Spell>().Concat(this.sheet.GrantedSpells).DistinctBy(s => s.Id);
        foreach (var level in spells.GroupBy(s => s.Level).OrderBy(l => l.Key))
        {
            flow.Section(level.Key == 0 ? Tr("Cantrips") : Tr($"Spells of level {level.Key}"));
            foreach (var spell in level.OrderBy(s => s.Name, Words.Order))
            {
                flow.Entry(spell.Name, Facts(spell), Plain(spell.Text));
            }
        }
    }

    private void Story(ColumnFlow flow)
    {
        (string Title, string Text)[] parts =
        [
            (Tr("Appearance"), this.Hero.Appearance), (Tr("Personality"), this.Hero.Personality), (Tr("Weaknesses"), string.Join('\n', this.Hero.Weaknesses.Select(w => $"- {w}"))), (Tr("Background story"), this.Hero.Backstory),
        ];
        foreach (var (title, text) in parts.Where(p => !string.IsNullOrWhiteSpace(p.Text)))
        {
            flow.Section(title);
            flow.Text(Plain(text));
        }
    }

    private float Heading(string text, float left, float width, float top)
    {
        PrintText.Draw(this.paper.Canvas, text, left, top + 11, PrintStyle.Section, PrintText.Accent);
        this.paper.Rule(left, left + width, top + 16, color: PrintText.Accent);
        return top + 18;
    }
}
