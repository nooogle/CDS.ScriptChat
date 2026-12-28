using CDS.ScriptChat.Core;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.TestHost.Demo;

/// <summary>
/// A conversation with one canned turn that proposes a patch edit, without a real provider
/// key — the fixture <c>--demo=patch</c> launches to show the diff/accept UI (Job 3's
/// <c>propose_script_patch</c>) in a real, painted window. Shared by the WinForms and Avalonia
/// test hosts.
/// </summary>
internal static class PatchDemo
{
    /// <summary>The reply the assistant turn carries once seeded — read back by UI tests.</summary>
    public const string Reply = "I've added a rebase step before the return, so downstream stages see aligned coordinates.";

    /// <summary>Creates a session with one seeded proposal turn, for a chat panel to attach.</summary>
    /// <param name="script">The script the patch is proposed against.</param>
    /// <returns>The session.</returns>
    public static async Task<ScriptChatSession> CreateSessionAsync(string script)
    {
        var call = new FunctionCallContent(
            Guid.NewGuid().ToString("N"),
            "propose_script_patch",
            new Dictionary<string, object?>
            {
                ["hunks"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["oldText"] = "var result = frame;",
                        ["newText"] = "var result = frame.Rebase();",
                    },
                },
                ["summary"] = "Rebase the frame before returning it.",
            });

        var session = new ScriptChatSession(new DemoToolCallChatClient(call, Reply));
        await session.SendAsync("Rebase the frame before returning it.", script);
        return session;
    }

    /// <summary>Replies with one scripted tool call, then plain text — no network call.</summary>
    private sealed class DemoToolCallChatClient(FunctionCallContent call, string followUpText) : IChatClient
    {
        private int _callCount;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var response = Interlocked.Increment(ref _callCount) == 1
                ? new ChatResponse(new ChatMessage(ChatRole.Assistant, [call]))
                : new ChatResponse(new ChatMessage(ChatRole.Assistant, followUpText));

            return Task.FromResult(response);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Streaming is deferred past v1 (D9).");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
