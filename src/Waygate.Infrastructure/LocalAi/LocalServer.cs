using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using Waygate.Core;

namespace Waygate.Infrastructure.LocalAi;

// One running llama-server or sd-server that only this computer can reach, and only with the key.
internal sealed class LocalServer : ILocalServer
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(4);

    private readonly Process process;
    private readonly string note;

    private LocalServer(Process process, LocalUse use, Uri address, string key, string note)
    {
        this.process = process;
        this.Use = use;
        this.Address = address;
        this.Key = key;
        this.note = note;
    }

    public LocalUse Use { get; }

    public Uri Address { get; }

    public string Key { get; }

    public bool IsRunning => !this.process.HasExited;

    public static async Task<LocalServer> StartAsync(LocalUse use, string program, IEnumerable<string> arguments, string runFolder, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(runFolder);
        var key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
        var port = FreePort();
        var name = use == LocalUse.Texts ? "texts" : "pictures";
        var keyFile = Path.Combine(runFolder, $"{name}-{port}.key");
        await File.WriteAllTextAsync(keyFile, key, cancellationToken);
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = runFolder };
        foreach (var argument in arguments.Concat(AddressOf(use, port)).Concat(["--api-key-file", keyFile]))
        {
            start.ArgumentList.Add(argument);
        }

        var log = new LocalLog(Path.Combine(runFolder, $"{name}.log"));
        var process = new Process { StartInfo = start };
        process.ErrorDataReceived += (_, e) => log.Write(e.Data);
        process.OutputDataReceived += (_, e) => log.Write(e.Data);
        LocalServer? server = null;
        try
        {
            process.Start();
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            server = new LocalServer(process, use, new Uri(string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{port}/"), UriKind.Absolute), key, LeftoverServers.Note(runFolder, process));
            await server.WaitAsync(cancellationToken);
            return server;
        }
        catch (Exception exception)
        {
            server?.Dispose();
            process.Dispose();
            throw exception is RuleException or Win32Exception or TimeoutException ? new RuleException($"The local AI did not start. The reason is in {log.Path}.", exception) : exception;
        }
        finally
        {
            File.Delete(keyFile);
        }
    }

    public static void Stop(Process process)
    {
        try
        {
            process.Kill(true);
            process.WaitForExit(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // It already ended or never started.
        }
    }

    public void Dispose()
    {
        Stop(this.process);
        this.process.Dispose();
        File.Delete(this.note);
    }

    private static string[] AddressOf(LocalUse use, int port)
    {
        var number = port.ToString(CultureInfo.InvariantCulture);
        return use == LocalUse.Texts ? ["--host", "127.0.0.1", "--port", number] : ["--listen-ip", "127.0.0.1", "--listen-port", number];
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private async Task WaitAsync(CancellationToken cancellationToken)
    {
        using var http = new HttpClient { BaseAddress = this.Address, Timeout = TimeSpan.FromSeconds(5) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", this.Key);
        var path = new Uri(this.Use == LocalUse.Texts ? "health" : "v1/models", UriKind.Relative);
        var began = Stopwatch.GetTimestamp();
        while (this.IsRunning)
        {
            if (Stopwatch.GetElapsedTime(began) > StartTimeout)
            {
                throw new TimeoutException();
            }

            try
            {
                using var response = await http.GetAsync(path, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                // It is not listening yet.
            }

            await Task.Delay(200, cancellationToken);
        }

        throw new RuleException("The program ended before it was ready.");
    }
}
