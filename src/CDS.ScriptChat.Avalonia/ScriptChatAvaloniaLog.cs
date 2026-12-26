using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Every log message the Avalonia package emits. Event IDs 2300–2399 belong to it; the rest are
/// Core's.
/// </summary>
/// <remarks>
/// No content at any level (D16, D17). In particular a link's URL is part of a reply, and the
/// exception from failing to open one contains it, so neither may be passed to a message here.
/// </remarks>
internal static partial class ScriptChatAvaloniaLog
{
    [LoggerMessage(
        EventId = 2300,
        EventName = "LinkOpenFailed",
        Level = LogLevel.Warning,
        Message = "A link could not be opened. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void LinkOpenFailed(this ILogger logger, string errorType, int errorCode);
}
