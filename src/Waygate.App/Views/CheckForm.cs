using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class CheckForm : UserControl
{
    private readonly GameContext game;
    private readonly HashSet<string> chosen = [];
    private readonly ContentControl others = new() { IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private Check check = new() { TargetNumber = 12, AllowsIdeas = true };

    public CheckForm(GameContext game)
    {
        this.game = game;
        var kinds = this.Kinds();
        var what = Ui.Choice(kinds, kinds[0], k => k.Name, this.Ask, Tr("What")).At(width: 270);
        this.check = this.check with { Kind = kinds[0].Kind, Ability = kinds[0].Ability, SkillId = kinds[0].SkillId };
        var target = Ui.Number(this.check.TargetNumber, n => this.check = this.check with { TargetNumber = (int?)n }, Tr("Target number"), 110).Align(HorizontalAlignment.Left);
        var presets = Ui.Flow(4, new[] { (Tr("Easy"), 10), (Tr("Medium"), 15), (Tr("Hard"), 20) }.Select(p => Ui.Link($"{p.Item1} {p.Item2}", () => target.Text = $"{p.Item2}")));
        var people = new HeroPicker(game, this.chosen);
        this.ShowOthers();
        this.Content = Ui.Column(10,
            what,
            this.others,
            Ui.Tick(Tr("Players may suggest something else"), this.check.AllowsIdeas, on => this.check = this.check with { AllowsIdeas = on }),
            target, presets,
            Ui.Choice(Enum.GetValues<RollMode>(), RollMode.Normal, m => Tr(m), m => this.check = this.check with { Mode = m }, Tr("How")).At(width: 270),
            Ui.Tick(Tr("Players see the target number"), false, on => this.check = this.check with { ShowsTargetNumber = on }),
            Ui.Label(Tr("Who?")),
            people,
            Ui.Primary(Tr("Let them roll"), async () =>
            {
                if ((await game.SendAsync(new CallCheck(this.check with { Id = Core.Ids.New(), CharacterIds = [.. this.chosen] }))).IsAccepted)
                {
                    people.Clear();
                    this.Sent?.Invoke(this, EventArgs.Empty);
                }
            }, Glyph.Star));
    }

    public event EventHandler? Sent;

    private void Ask((string Name, CheckKind Kind, Ability Ability, string? SkillId) wanted)
    {
        this.check = this.check with { Kind = wanted.Kind, Ability = wanted.Ability, SkillId = wanted.SkillId };
        this.ShowOthers();
    }

    private void ShowOthers()
    {
        var open = CheckWays.All(this.game);
        open.RemoveAll(this.check.OtherWays.Contains);
        var chips = this.check.OtherWays.Select(w => Ui.Button(this.NameOf(w), () => this.SetOthers(this.check.OtherWays.Where(o => o != w)), Glyph.Clear).Tip(Tr("Remove")));
        var more = Ui.Choice(open, null, this.NameOf, w => this.SetOthers(this.check.OtherWays.Append(w)), Tr("Or also"), Tr("Another way…")).At(width: 270);
        this.others.Content = Ui.Column(6, more, this.check.OtherWays.Count > 0 ? Ui.Flow(6, chips) : null);
    }

    private string NameOf(CheckWay way) => ChallengeCard.NameOf(this.game, this.check.Kind, way);

    private void SetOthers(IEnumerable<CheckWay> ways)
    {
        this.check = this.check with { OtherWays = [.. ways] };
        this.ShowOthers();
    }

    private List<(string Name, CheckKind Kind, Ability Ability, string? SkillId)> Kinds() =>
    [
        .. this.game.Pack.Skills.OrderBy(s => s.Name, StringComparer.CurrentCulture).Select(s => (Tr(s.Name), CheckKind.Skill, s.Ability, (string?)s.Id)),
        .. Enum.GetValues<Ability>().Select(a => (Tr($"{a} check"), CheckKind.Ability, a, (string?)null)),
        .. Enum.GetValues<Ability>().Select(a => (Tr($"{a} save"), CheckKind.Save, a, (string?)null)),
    ];
}
