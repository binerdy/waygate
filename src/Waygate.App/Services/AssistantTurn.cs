using System.Text;

namespace Waygate.App.Services;

public sealed class AssistantTurn(string question)
{
    private readonly StringBuilder written = new();

    public string Question { get; } = question;

    public string Answer => this.written.ToString();

    public string Activity { get; set; } = Tr("Thinking…");

    public string? Problem { get; set; }

    public bool IsRunning { get; set; } = true;

    public void Add(string text) => this.written.Append(text);
}
