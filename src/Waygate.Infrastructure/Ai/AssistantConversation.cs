using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.AI;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Waygate.Core;
using FunctionCallContent = Microsoft.SemanticKernel.FunctionCallContent;
using FunctionResultContent = Microsoft.SemanticKernel.FunctionResultContent;

namespace Waygate.Infrastructure.Ai;

internal sealed class AssistantConversation(Kernel kernel, string instructions, ChatHistory history, CampaignTools tools, ChannelWriter<AssistantEvent> writer)
{
    private const int MaxRounds = 8;
    private const int MaxResult = 24_000;
    private const int MaxSummary = 120;

    private readonly IChatCompletionService chat = kernel.GetRequiredService<IChatCompletionService>();
    private readonly List<KernelFunction> functions = [.. tools.Functions.Select(f => f.AsKernelFunction())];
    private bool hasWritten;
    private bool hasUsedTools;

    public async Task AnswerAsync(CancellationToken cancellationToken)
    {
        for (var round = 1; round <= MaxRounds; round++)
        {
            var (text, calls) = await this.StreamAsync(FunctionChoiceBehavior.Auto(this.functions, autoInvoke: false), cancellationToken);
            if (calls.Count == 0)
            {
                this.Finish(text);
                return;
            }

            await this.InvokeAsync(text, calls, cancellationToken);
            this.hasUsedTools = true;
        }

        this.Finish((await this.StreamAsync(FunctionChoiceBehavior.None(this.functions), cancellationToken)).Text);
    }

    private static string Summarize(string result)
    {
        var line = result.Split('\n', 2)[0].TrimEnd(':');
        return line.Length <= MaxSummary ? line : $"{line[..MaxSummary]}…";
    }

    private void Finish(string text)
    {
        if (string.IsNullOrWhiteSpace(text) && this.hasUsedTools)
        {
            // Small models often say nothing after their last tool, and some services expect an answer before the next question.
            history.AddAssistantMessage("Done.");
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new RuleException("The AI model sent an empty answer.");
        }

        history.AddAssistantMessage(text);
    }

    private async Task<(string Text, IReadOnlyList<FunctionCallContent> Calls)> StreamAsync(FunctionChoiceBehavior behavior, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        var calls = new FunctionCallContentBuilder();
        var written = new WrittenCalls(tools.Functions.Select(f => f.Name));
        var request = new ChatHistory([new ChatMessageContent(AuthorRole.System, instructions), .. history]);
        var settings = new OpenAIPromptExecutionSettings { FunctionChoiceBehavior = behavior };
        await foreach (var update in this.chat.GetStreamingChatMessageContentsAsync(request, settings, kernel, cancellationToken))
        {
            calls.Append(update);
            this.Show(written.Read(update.Content ?? string.Empty), text);
        }

        var (rest, writtenCalls) = written.Finish();
        this.Show(rest, text);
        this.hasWritten |= text.Length > 0;
        return (text.ToString(), [.. calls.Build(), .. writtenCalls]);
    }

    private void Show(string content, StringBuilder text)
    {
        if (content.Length == 0)
        {
            return;
        }

        // Text before and after a tool call belongs to separate messages.
        var isNewMessage = text.Length == 0 && this.hasWritten;
        text.Append(content);
        writer.TryWrite(new TextDelta(isNewMessage ? $"\n\n{content}" : content));
    }

    private async Task InvokeAsync(string text, IReadOnlyList<FunctionCallContent> calls, CancellationToken cancellationToken)
    {
        var request = new ChatMessageContent(AuthorRole.Assistant, text.Length > 0 ? text : null);
        foreach (var call in calls)
        {
            request.Items.Add(call);
        }

        history.Add(request);
        foreach (var call in calls)
        {
            var proposals = new List<string>();
            var result = await this.InvokeAsync(call, proposals, cancellationToken);
            history.Add(new FunctionResultContent(call, result).ToChatMessage());
            writer.TryWrite(new ToolUsed(call.FunctionName, Summarize(result)));
            foreach (var id in proposals)
            {
                writer.TryWrite(new ProposalCreated(id));
            }
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The model gets the error and can correct its call.")]
    private async Task<string> InvokeAsync(FunctionCallContent call, List<string> proposals, CancellationToken cancellationToken)
    {
        var function = tools.Functions.FirstOrDefault(f => string.Equals(f.Name, call.FunctionName, StringComparison.Ordinal));
        if (function is null)
        {
            return $"There is no tool called {call.FunctionName}.";
        }

        tools.Proposed += Remember;
        try
        {
            // Models send null for parameters they leave out, which numbers cannot take.
            var arguments = new AIFunctionArguments((call.Arguments ?? []).Where(a => a.Value is not null).ToDictionary(a => a.Key, a => ToolArgument.Restore(function, a.Key, a.Value)));
            var result = await function.InvokeAsync(arguments, cancellationToken) as string ?? string.Empty;
            return result.Length <= MaxResult ? result : $"{result[..MaxResult]}…";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return $"The call failed: {exception.Message}";
        }
        finally
        {
            tools.Proposed -= Remember;
        }

        void Remember(object? sender, ProposedEventArgs e) => proposals.Add(e.ProposalId);
    }
}
