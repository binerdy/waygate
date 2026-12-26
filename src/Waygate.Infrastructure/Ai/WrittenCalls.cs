using System.Text;
using Microsoft.SemanticKernel;
using FunctionCallContent = Microsoft.SemanticKernel.FunctionCallContent;

namespace Waygate.Infrastructure.Ai;

// Small models sometimes write a tool call into their answer: propose_entry{name:<|"|>Silas<|"|>} or propose_entry(name="Silas").
internal sealed class WrittenCalls(IEnumerable<string> tools)
{
    private readonly string[] beginnings = [.. from tool in tools from before in new[] { "<|tool_call>call:", "call:", string.Empty } from bracket in "{(" select $"{before}{tool}{bracket}"];
    private string held = string.Empty;
    private bool isCall;

    // Returns what can be shown already.
    public string Read(string text)
    {
        this.held += text;
        if (this.isCall)
        {
            return string.Empty;
        }

        var start = this.Find(this.held);
        this.isCall = start >= 0;
        return this.Release(this.isCall ? start : this.held.Length - this.PossibleBeginning());
    }

    public (string Text, IReadOnlyList<FunctionCallContent> Calls) Finish()
    {
        var calls = new List<FunctionCallContent>();
        var text = new StringBuilder();
        var rest = this.held;
        while (this.Find(rest) is >= 0 and var start)
        {
            var beginning = Array.Find(this.beginnings, b => rest[start..].StartsWith(b, StringComparison.Ordinal))!;
            var open = start + beginning.Length - 1;
            var length = LooseObject.Read(rest[open..], out var arguments);
            if (arguments is null)
            {
                break;
            }

            text.Append(rest[..start]);
            calls.Add(new FunctionCallContent(beginning[..^1].Split(':')[^1], id: $"written-{Guid.NewGuid():N}", arguments: new KernelArguments(arguments.ToDictionary(a => a.Key, a => (object?)a.Value))));
            rest = rest[(open + length)..].Replace("<tool_call|>", string.Empty, StringComparison.Ordinal).TrimStart();
        }

        this.held = string.Empty;
        return (text.Append(rest).ToString(), calls);
    }

    private string Release(int length)
    {
        var text = this.held[..length];
        this.held = this.held[length..];
        return text;
    }

    private int Find(string text) => this.beginnings.Select(b => text.IndexOf(b, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();

    private int PossibleBeginning() =>
        Enumerable.Range(0, this.held.Length)
            .Where(i => this.beginnings.Any(b => b.StartsWith(this.held[i..], StringComparison.Ordinal)))
            .Select(i => this.held.Length - i)
            .FirstOrDefault();
}
