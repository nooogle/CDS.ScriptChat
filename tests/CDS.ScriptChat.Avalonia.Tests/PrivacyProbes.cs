using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Net;
using System.Runtime.InteropServices;

using Avalonia.Logging;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>A local web server that records every request.</summary>
internal sealed class Canary : IDisposable
{
    private readonly HttpListener _listener = new();

    public Canary()
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        Origin = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}";
        probe.Stop();
        _listener.Prefixes.Add(Origin + "/");
        _listener.Start();
        _ = Task.Run(ServeAsync);
    }

    public string Origin { get; }

    public ConcurrentBag<string> Requests { get; } = [];

    public void Dispose() => _listener.Close();

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await _listener.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }

            Requests.Add(context.Request.Url!.AbsolutePath);

            // A closing viewer drops its connections. That must not stop the server, or the "no
            // request" test would pass because nothing was listening.
            try
            {
                await context.Response.OutputStream.WriteAsync(HostileReply.Png);
                context.Response.Close();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or IOException)
            {
                context.Response.Abort();
            }
        }
    }
}

/// <summary>Counts outgoing requests, connections and name look-ups anywhere in the process.</summary>
internal sealed class NetworkEvents : EventListener
{
    private int _count;

    public int Count => _count;

    public void Reset() => _count = 0;

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name is "System.Net.Http" or "System.Net.Sockets" or "System.Net.NameResolution")
        {
            EnableEvents(eventSource, EventLevel.Verbose, EventKeywords.All);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventName is "RequestStart" or "ConnectStart" or "ResolutionStart")
        {
            Interlocked.Increment(ref _count);
        }
    }
}

/// <summary>Takes everything Avalonia logs, at every level, as a host that logs too much would.</summary>
internal sealed class CapturingSink : ILogSink
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyCollection<string> Lines => _lines;

    public bool IsEnabled(LogEventLevel level, string area) => true;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        _lines.Enqueue($"{level} {area} {source} {messageTemplate}");

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
        _lines.Enqueue($"{level} {area} {source} {messageTemplate} | {string.Join(" | ", propertyValues)}");

    public IEnumerable<string> LinesWith(string text) => _lines.Where(l => l.Contains(text, StringComparison.Ordinal));

    public void Clear() => _lines.Clear();
}

/// <summary>How many bytes this process has written, to anything. Windows only.</summary>
internal static class ProcessWrites
{
    public static ulong Bytes
    {
        get
        {
            GetProcessIoCounters(System.Diagnostics.Process.GetCurrentProcess().Handle, out var counters);
            return counters.WriteBytes;
        }
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes;
    }
}

/// <summary>A reply that tries every way we know of to load something.</summary>
internal static class HostileReply
{
    private const string PngText =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    /// <summary>Gets one opaque pixel.</summary>
    public static byte[] Png { get; } = Convert.FromBase64String(PngText);

    public static string Build(string origin, string file) => $"""
        ![a]({origin}/md.png) ![b][ref] [![c]({origin}/linked.png)](https://example.com/)

        <img src="{origin}/html.png"> <picture><source srcset="{origin}/src.png"><img src="{origin}/pic.png"></picture>

        <div align="center"><img src="{origin}/div.png"></div>

        <video src="{origin}/v.mp4"></video><iframe src="{origin}/frame"></iframe><link rel="stylesheet" href="{origin}/s.css">

        ![svg]({origin}/x.svg) ![theme]({origin}/t.png#gh-light-mode-only) ![sized]({origin}/s.png =40x40)

        ![local]({new Uri(file).AbsoluteUri}) ![rooted]({file.Replace('\\', '/')}) ![data](data:image/png;base64,{PngText})

        ![yt](https://youtu.be/dQw4w9WgXcQ)

        | ![cell]({origin}/cell.png) | b |
        |---|---|
        | <img src="{origin}/cell2.png"> | [x]({origin}/link-only) |

        ```mermaid
        graph LR; A-->B
        ```

        [ref]: {origin}/ref.png
        """;
}
