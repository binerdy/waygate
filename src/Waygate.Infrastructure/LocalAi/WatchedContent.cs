using System.Net;

namespace Waygate.Infrastructure.LocalAi;

// Tells when an answer has been read to its end or was given up.
internal sealed class WatchedContent : HttpContent
{
    private readonly HttpContent content;
    private Action? done;

    public WatchedContent(HttpContent content, Action done)
    {
        this.content = content;
        this.done = done;
        foreach (var (name, values) in content.Headers.NonValidated)
        {
            this.Headers.TryAddWithoutValidation(name, values);
        }
    }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        await this.content.CopyToAsync(stream, context);
        this.Finish();
    }

    protected override async Task<Stream> CreateContentReadStreamAsync() => new WatchedStream(await this.content.ReadAsStreamAsync(), this.Finish);

    protected override bool TryComputeLength(out long length)
    {
        length = this.content.Headers.ContentLength ?? 0;
        return this.content.Headers.ContentLength is not null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.content.Dispose();
            this.Finish();
        }

        base.Dispose(disposing);
    }

    private void Finish() => Interlocked.Exchange(ref this.done, null)?.Invoke();
}
