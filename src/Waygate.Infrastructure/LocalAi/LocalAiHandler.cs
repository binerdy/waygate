using System.Net.Http.Headers;

namespace Waygate.Infrastructure.LocalAi;

// Leads requests for the local AI to its program, which is started when it is needed.
internal sealed class LocalAiHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    public LocalAiService? Service { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (this.Service is not { } service || LocalAiService.UseOf(request.RequestUri) is not { } use)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var asked = request.RequestUri!;
        var server = await service.EnterAsync(use, cancellationToken);
        var isHandedOver = false;
        try
        {
            request.RequestUri = new Uri(server.Address, asked.PathAndQuery.TrimStart('/'));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", server.Key);
            var response = await base.SendAsync(request, cancellationToken);
            response.Content = new WatchedContent(response.Content, () => service.Leave(server));
            isHandedOver = true;
            return response;
        }
        finally
        {
            // A second attempt with the same request has to find its way here again.
            request.RequestUri = asked;
            if (!isHandedOver)
            {
                service.Leave(server);
            }
        }
    }
}
