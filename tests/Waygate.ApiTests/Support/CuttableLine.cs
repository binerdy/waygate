using System.Net;
using System.Net.Sockets;

namespace Waygate.ApiTests.Support;

// Forwards bytes to the hub until somebody pulls the plug; later connections work again.
public sealed class CuttableLine : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> open = [];
    private readonly int target;

    public CuttableLine(int target)
    {
        this.target = target;
        this.listener.Start();
        _ = this.AcceptAsync();
    }

    public int Port => ((IPEndPoint)this.listener.LocalEndpoint).Port;

    public void Cut()
    {
        lock (this.open)
        {
            foreach (var client in this.open)
            {
                client.Close();
            }

            this.open.Clear();
        }
    }

    public void Dispose()
    {
        this.listener.Dispose();
        this.Cut();
    }

    private static async Task PumpAsync(TcpClient from, TcpClient to)
    {
        try
        {
            await from.GetStream().CopyToAsync(to.GetStream());
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // This is the pulled plug.
        }
        finally
        {
            from.Close();
            to.Close();
        }
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var client = await this.listener.AcceptTcpClientAsync();
                var server = new TcpClient();
                await server.ConnectAsync(IPAddress.Loopback, this.target);
                lock (this.open)
                {
                    this.open.AddRange([client, server]);
                }

                _ = PumpAsync(client, server);
                _ = PumpAsync(server, client);
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }
}
