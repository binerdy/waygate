using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.SemanticKernel.ChatCompletion;
using Waygate.Core;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

public sealed class CampaignAssistant(IGameSession session, AiSettings settings, HttpClient? httpClient = null, SuggestionBox? suggestions = null)
{
    private const int MaxHistory = 60;

    private readonly CampaignTools tools = new(session, suggestions);
    private readonly ChatHistory history = [];
    private int isAnswering;

    public async IAsyncEnumerable<AssistantEvent> AskAsync(string question, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref this.isAnswering, 1) == 1)
        {
            yield return new Failed("The assistant is still answering the previous question.");
            yield break;
        }

        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var channel = Channel.CreateUnbounded<AssistantEvent>(new UnboundedChannelOptions { SingleReader = true });
        var run = Task.Run(() => this.RunAsync(question, channel.Writer, stopping.Token), CancellationToken.None);
        try
        {
            await foreach (var assistantEvent in channel.Reader.ReadAllAsync(cancellationToken))
            {
                yield return assistantEvent;
            }
        }
        finally
        {
            await stopping.CancelAsync();
            await run;
            Volatile.Write(ref this.isAnswering, 0);
        }
    }

    public Task<string> DraftBackstoryAsync(Character character, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        return this.WriteAsync(AssistantPrompts.Backstory(character, session), cancellationToken);
    }

    public Task<string> WriteRecordAsync(string facts, string rolls, string notes, string before, CancellationToken cancellationToken = default) =>
        this.WriteAsync(AssistantPrompts.Record(session, facts, rolls, notes, before), cancellationToken);

    public Task<string> DescribePictureAsync(CatalogEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return this.WriteAsync(AssistantPrompts.Picture(entry, session), cancellationToken);
    }

    public Task<string> DescribePictureAsync(Character character, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        return this.WriteAsync(AssistantPrompts.Picture(character, session), cancellationToken);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Any failure is forwarded to the reader through the channel.")]
    private async Task RunAsync(string question, ChannelWriter<AssistantEvent> writer, CancellationToken cancellationToken)
    {
        this.ForgetOldest();
        var known = this.history.Count;
        try
        {
            var kernel = AiKernel.Create(settings, httpClient ?? AiHttp.Shared);
            this.history.AddUserMessage(question);
            await new AssistantConversation(kernel, AssistantPrompts.System(session), this.history, this.tools, writer).AnswerAsync(cancellationToken);
            writer.TryWrite(new Completed());
            writer.TryComplete();
        }
        catch (Exception exception)
        {
            // A half answered question would make every later request invalid.
            this.history.RemoveRange(known, this.history.Count - known);
            if (cancellationToken.IsCancellationRequested)
            {
                writer.TryComplete(exception);
                return;
            }

            writer.TryWrite(new Failed(this.Describe(exception)));
            writer.TryComplete();
        }
    }

    private async Task<string> WriteAsync(string prompt, CancellationToken cancellationToken)
    {
        try
        {
            var chat = AiKernel.Create(settings, httpClient ?? AiHttp.Shared).GetRequiredService<IChatCompletionService>();
            var answer = await chat.GetChatMessageContentAsync(prompt, cancellationToken: cancellationToken);
            return string.IsNullOrWhiteSpace(answer.Content) ? throw new RuleException("The AI model sent an empty answer.") : answer.Content.Trim();
        }
        catch (Exception exception) when (exception is not RuleException && !cancellationToken.IsCancellationRequested)
        {
            throw new RuleException(this.Describe(exception));
        }
    }

    private string Describe(Exception exception) => exception is RuleException ? exception.Message : AiErrors.Describe(exception, AiEndpoint.Of(settings), settings.ApiKey);

    // Cut only in front of a question: an answer to a tool call without that call is rejected by the service.
    private void ForgetOldest()
    {
        while (this.history.Count > MaxHistory)
        {
            var next = this.history.Skip(1).TakeWhile(m => m.Role != AuthorRole.User).Count() + 1;
            this.history.RemoveRange(0, next);
        }
    }
}
