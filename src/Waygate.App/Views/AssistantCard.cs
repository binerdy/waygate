using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public sealed partial class AssistantCard : UserControl
{
    private readonly GameContext game;
    private readonly AssistantTurn turn;
    private readonly TextBlock activity = Ui.Soft(string.Empty, 12);
    private readonly Border answer = new();

    public AssistantCard(GameContext game, AssistantTurn turn)
    {
        this.game = game;
        this.turn = turn;
        var question = Ui.Card(Ui.Text(turn.Question), 12, "AccentSoftBrush").Align(HorizontalAlignment.Right);
        question.MaxWidth = 620;
        this.Content = Ui.Column(12, question, Ui.Card(Ui.Column(6, this.activity, this.answer), 14));
        this.Show();
    }

    public void Show()
    {
        this.activity.Text = this.turn.Activity;
        this.activity.Visibility = this.turn.Activity.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.answer.Child = this.turn.Problem is { } problem ? Ui.Text(Read(problem), 15, "DangerBrush") : this.Written();
    }

    private TextBlock Written()
    {
        var block = Ui.Rich(Markdown.Tidy(this.turn.Answer), this.game.Open, 15);
        block.IsTextSelectionEnabled = true;
        return block;
    }
}
