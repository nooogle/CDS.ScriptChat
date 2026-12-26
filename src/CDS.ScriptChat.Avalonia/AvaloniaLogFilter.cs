using Avalonia.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Keeps conversations, scripts and API keys out of Avalonia's own log (D33).
/// </summary>
/// <remarks>
/// <para>
/// Avalonia logs the value of every property set on any control, the value in a failed binding,
/// and whole exceptions. Its logger is one static sink for the process, so the filter applies to
/// the whole app and not just to the chat panel: property values are dropped, and any other value
/// that could hold content is replaced by its type name.
/// </para>
/// <para>
/// <see cref="ScriptChatPanel"/> installs this itself, and checks it again as it is used. Call
/// <see cref="EnsureInstalled"/> only if the app sets <see cref="Logger.Sink"/> after creating a
/// panel, straight after doing so.
/// </para>
/// </remarks>
public static class AvaloniaLogFilter
{
    private static readonly Lock s_lock = new();

    /// <summary>
    /// Puts the filter in front of the current <see cref="Logger.Sink"/>. Does nothing if it is
    /// already there, or if Avalonia is not logging at all.
    /// </summary>
    public static void EnsureInstalled()
    {
        if (Logger.Sink is null or ContentFilteringLogSink)
        {
            return;
        }

        lock (s_lock)
        {
            if (Logger.Sink is { } sink and not ContentFilteringLogSink)
            {
                Logger.Sink = new ContentFilteringLogSink(sink);
            }
        }
    }
}
