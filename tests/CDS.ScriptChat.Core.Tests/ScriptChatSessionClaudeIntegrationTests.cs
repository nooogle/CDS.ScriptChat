using System.Text.Json;

using Anthropic;

using AwesomeAssertions;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Runs <see cref="ScriptChatSession"/> over the real Anthropic SDK and a fake transport, to show
/// that a conversation only ever grows. From Opus 5.6 and Sonnet 5.6, Claude answers with a 400
/// when anything before a returned thinking block has changed (D38).
/// </summary>
/// <remarks>
/// This proves what is sent, not how the live API answers it. Nothing here talks to the real API
/// (D3).
/// </remarks>
[TestClass]
[TestCategory("Session")]
public sealed class ScriptChatSessionClaudeIntegrationTests
{
    /// <summary>A thinking block as Claude returns it by default: signed, with no text.</summary>
    private const string ThinkingBlock = """{ "type": "thinking", "thinking": "", "signature": "c2lnbmF0dXJl" }""";

    private const string ProposeBlock = """
        {
          "type": "tool_use",
          "id": "toolu_bump_x",
          "name": "propose_script_edit",
          "input": { "newScript": "var x = 2;", "summary": "Bump x" }
        }
        """;

    [TestMethod]
    [DataRow(EditDisposition.Accepted)]
    [DataRow(EditDisposition.Rejected)]
    public async Task SendAsync_AfterADecision_RepeatsEverythingAlreadySentUnchanged(EditDisposition disposition)
    {
        var handler = new RecordingHttpMessageHandler(
            Response("tool_use", ThinkingBlock, ProposeBlock),
            Response("end_turn", ThinkingBlock, """{ "type": "text", "text": "Done." }"""),
            Response("end_turn", """{ "type": "text", "text": "Sure." }"""));

        using var client = new AnthropicClient
        {
            ApiKey = "test-key",
            HttpClient = new HttpClient(handler),
            MaxRetries = 0,
        };

        var session = new ScriptChatSession(client.AsIChatClient("claude-opus-5-6", 1000));
        await session.SendAsync("Set x to 2", "var x = 1;");
        session.SetEditDisposition(session.Turns.Count - 1, disposition);
        await session.SendAsync("Thanks", "var x = 1;");

        using var before = JsonDocument.Parse(handler.RequestBodies[1]);
        using var after = JsonDocument.Parse(handler.RequestBodies[2]);

        after.RootElement.GetProperty("system").GetRawText()
            .Should().Be(before.RootElement.GetProperty("system").GetRawText());
        after.RootElement.GetProperty("tools").GetRawText()
            .Should().Be(before.RootElement.GetProperty("tools").GetRawText());

        var sent = Messages(before);
        var resent = Messages(after);
        resent.Take(sent.Count).Should().Equal(sent);

        // The reply that ended the first turn, then the new message with the decision in it.
        resent.Should().HaveCount(sent.Count + 2);
        resent[^1].Should().Contain($"The user {disposition.ToString().ToLowerInvariant()} the edit you proposed (Bump x).");
        resent.Count(message => message.Contains("c2lnbmF0dXJl", StringComparison.Ordinal))
            .Should().Be(2, "Claude's signed thinking blocks go back with the replies they came in");
    }

    private static List<string> Messages(JsonDocument request) =>
        [.. request.RootElement.GetProperty("messages").EnumerateArray().Select(m => m.GetRawText())];

    private static string Response(string stopReason, params string[] blocks) => $$"""
        {
          "id": "msg_test",
          "type": "message",
          "role": "assistant",
          "model": "claude-opus-5-6",
          "content": [ {{string.Join(", ", blocks)}} ],
          "stop_reason": "{{stopReason}}",
          "stop_sequence": null,
          "usage": { "input_tokens": 10, "output_tokens": 5 }
        }
        """;
}
