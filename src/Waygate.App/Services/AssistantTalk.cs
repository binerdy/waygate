using Waygate.Infrastructure.Ai;

namespace Waygate.App.Services;

// Belongs to the open campaign and not to its page, so an answer goes on while another page is open.
public sealed class AssistantTalk(GameContext game) : IAsyncDisposable
{
    private readonly List<AssistantTurn> history = [];
    private CampaignAssistant? assistant;
    private AiSettings? used;
    private CancellationTokenSource stopping = new();
    private Task running = Task.CompletedTask;
    private bool isPageOpen;

    public event EventHandler? Changed;

    public IReadOnlyList<AssistantTurn> Turns => this.history;

    public string Question { get; set; } = string.Empty;

    public bool IsRunning => this.history is [.., { IsRunning: true }];

    public bool HasNews { get; private set; }

    public bool IsWatched
    {
        get
        {
            return this.isPageOpen;
        }

        set
        {
            this.isPageOpen = value;
            if (value && this.HasNews)
            {
                this.HasNews = false;
                game.Refresh();
            }
        }
    }

    public Task AskAsync(string question)
    {
        var settings = game.Services.Settings.Ai;
        if (!settings.IsChatReady)
        {
            Toaster.Fail(Tr("Enter an endpoint and a model in the settings first."));
            return Task.CompletedTask;
        }

        if (this.IsRunning)
        {
            Toaster.Fail("The assistant is still answering the previous question.");
            return Task.CompletedTask;
        }

        if (this.assistant is null || this.used != settings)
        {
            this.assistant = new CampaignAssistant(game.Session, settings, suggestions: game.Suggestions);
            this.used = settings;
        }

        this.Question = string.Empty;
        this.running = this.AnswerAsync(this.assistant, question);
        return this.running;
    }

    public Task StopAsync() => this.stopping.CancelAsync();

    public async ValueTask DisposeAsync()
    {
        this.isPageOpen = true;
        await this.StopAsync();
        await this.running;
        this.stopping.Dispose();
    }

    private static void Take(AssistantTurn turn, AssistantEvent step)
    {
        switch (step)
        {
            case TextDelta delta: turn.Add(delta.Text); break;
            case ToolUsed tool: turn.Activity = tool.Summary; break;
            case ProposalCreated: turn.Activity = Tr("Added a suggestion on the right."); break;
            case Failed failed: turn.Problem = failed.Message; break;
            default: turn.Activity = string.Empty; break;
        }
    }

    private async Task AnswerAsync(CampaignAssistant answering, string question)
    {
        var turn = new AssistantTurn(question);
        this.history.Add(turn);
        this.stopping.Dispose();
        this.stopping = new CancellationTokenSource();
        this.Tell();
        game.Refresh();
        try
        {
            await foreach (var step in answering.AskAsync(question, this.stopping.Token))
            {
                Take(turn, step);
                this.Tell();
            }

            turn.Activity = string.Empty;
        }
        catch (OperationCanceledException)
        {
            turn.Activity = Tr("Stopped.");
        }
        finally
        {
            turn.IsRunning = false;
        }

        this.HasNews = !this.IsWatched;
        this.Tell();
        game.Refresh();
        if (this.HasNews)
        {
            Toaster.Say(Tr("The assistant has answered."));
        }
    }

    private void Tell() => this.Changed?.Invoke(this, EventArgs.Empty);
}
