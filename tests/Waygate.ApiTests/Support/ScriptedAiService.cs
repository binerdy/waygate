using System.Net;
using System.Text;
using System.Text.Json;

namespace Waygate.ApiTests.Support;

// Answers like an OpenAI-compatible service, in the order the answers were added.
public sealed class ScriptedAiService : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> scripted = new();
    private readonly List<(Uri Address, string? Authorization, string Body)> received = [];

    public IReadOnlyList<(Uri Address, string? Authorization, string Body)> Requests => this.received;

    public HttpClient Client() => new(this, disposeHandler: false);

    public ScriptedAiService Says(params string[] parts) =>
        this.Streams([.. parts.Select(p => JsonSerializer.Serialize(new { choices = new[] { new { index = 0, delta = new { role = "assistant", content = p } } } }))]);

    public ScriptedAiService Calls(string tool, object arguments) =>
        this.Streams(JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    index = 0,
                    delta = new
                    {
                        role = "assistant",
                        tool_calls = new[] { new { index = 0, id = $"call-{this.scripted.Count}", type = "function", function = new { name = tool, arguments = JsonSerializer.Serialize(arguments) } } },
                    },
                },
            },
        }));

    public ScriptedAiService Answers(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json")
    {
        this.scripted.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
        return this;
    }

    public ScriptedAiService Sends(byte[] content)
    {
        this.scripted.Enqueue(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        return this;
    }

    public ScriptedAiService Fails(Exception exception)
    {
        this.scripted.Enqueue(() => throw exception);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        this.received.Add((request.RequestUri!, request.Headers.Authorization?.ToString(), body));
        return this.scripted.TryDequeue(out var answer) ? answer() : throw new InvalidOperationException("No answer is scripted for this request.");
    }

    private ScriptedAiService Streams(params string[] chunks) =>
        this.Answers(string.Concat(chunks.Append("[DONE]").Select(c => $"data: {(c[0] == '{' ? $"{{\"id\":\"x\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"test\",{c[1..]}" : c)}\n\n")), mediaType: "text/event-stream");
}
