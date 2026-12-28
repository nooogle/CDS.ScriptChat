using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.TestHost.Demo;

/// <summary>
/// A conversation with one canned turn carrying Markdown prose and a table, without a real
/// provider key — the fixture <c>--demo=markdown</c> launches to show the transcript in a real,
/// painted window. Shared by the WinForms and Avalonia test hosts.
/// </summary>
internal static class MarkdownDemo
{
    /// <summary>The reply an assistant turn carries once seeded — read back by UI tests.</summary>
    public const string Reply = """
        For faint, thin, *straight* lines you generally need two stages: enhance the evidence, then fit lines.

        **Detectors**

        | API | Notes |
        |---|---|
        | `Cv2.HoughLines(img, rho, theta, threshold, srn, stn)` | Accumulates along the whole line — the most sensitive option for long faint lines. |
        | `Cv2.HoughLinesP(img, rho, theta, threshold, minLineLength, maxLineGap)` | Gives endpoints; `maxLineGap` bridges dropouts in a broken faint line. |
        """;

    /// <summary>Creates a session with one seeded turn, for a chat panel to attach.</summary>
    /// <param name="script">The script text the seeded turn is sent against.</param>
    /// <returns>The session.</returns>
    public static async Task<ScriptChatSession> CreateSessionAsync(string script)
    {
        var session = new ScriptChatSession(new EchoChatClient(Reply));
        await session.SendAsync("Show me a table of line detectors.", script);
        return session;
    }
}
