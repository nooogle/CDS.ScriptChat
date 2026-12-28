using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.AI;

using OpenAI;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Exercises <see cref="ScriptChatSession"/>'s handling of an accepted edit (UC2) through the same
/// pipeline production code actually uses — a real OpenAI SDK client wrapped with
/// <c>UseFunctionInvocation</c> by <see cref="ScriptChatSession"/> itself — instead of the
/// hand-rolled <see cref="FakeChatClient"/> used everywhere else.
/// </summary>
/// <remarks>
/// <see cref="ScriptChatSessionTests"/> proves the same against <see cref="FakeChatClient"/>, which
/// never touches JSON. This class shows that the decision survives the OpenAI adapter's own wire
/// format, still without a real network call or API key (D3).
/// </remarks>
[TestClass]
[TestCategory("Session")]
public sealed class ScriptChatSessionOpenAIIntegrationTests
{
    private const string ProposeToolCallResponse = """
        {
          "id": "chatcmpl-1",
          "object": "chat.completion",
          "created": 1700000000,
          "model": "gpt-5",
          "choices": [
            {
              "index": 0,
              "message": {
                "role": "assistant",
                "content": null,
                "tool_calls": [
                  {
                    "id": "call_bump_x",
                    "type": "function",
                    "function": {
                      "name": "propose_script_edit",
                      "arguments": "{\"newScript\":\"var x = 2;\",\"summary\":\"Bump x\"}"
                    }
                  }
                ]
              },
              "finish_reason": "tool_calls"
            }
          ],
          "usage": { "prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15 }
        }
        """;

    private static string TextResponse(string id, string text) => $$"""
        {
          "id": "{{id}}",
          "object": "chat.completion",
          "created": 1700000000,
          "model": "gpt-5",
          "choices": [
            {
              "index": 0,
              "message": { "role": "assistant", "content": "{{text}}" },
              "finish_reason": "stop"
            }
          ],
          "usage": { "prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15 }
        }
        """;

    [TestMethod]
    public async Task SetEditDisposition_Accepted_ReachesOpenAIInTheNextUserMessage()
    {
        var handler = new RecordingHttpMessageHandler(
            ProposeToolCallResponse,
            TextResponse("chatcmpl-2", "Done."),
            TextResponse("chatcmpl-3", "Sure, anything else?"));

        var transport = new HttpClientPipelineTransport(new HttpClient(handler));
        var openAIClient = new OpenAIClient(new ApiKeyCredential("test-key"), new OpenAIClientOptions { Transport = transport });

        // Deliberately not wrapped with UseFunctionInvocation here — ScriptChatSession does that
        // itself in its constructor, exactly as it would for a client built by
        // ScriptChatClientFactory.CreateOpenAIClient.
        var chatClient = openAIClient.GetChatClient("gpt-5").AsIChatClient();

        var session = new ScriptChatSession(chatClient);

        await session.SendAsync("Set x to 2", "var x = 1;");
        var turnIndex = session.Turns.Count - 1;
        session.Turns[turnIndex].HasProposedEdit.Should().BeTrue();

        session.SetEditDisposition(turnIndex, EditDisposition.Accepted);
        await session.SendAsync("Thanks", "var x = 2;");

        // Request 0: initial "Set x to 2" call. Request 1: the follow-up after the function
        // invocation client appends the tool result. Request 2: the "Thanks" turn, which should
        // carry the decision and leave the tool result as it was sent.
        using var lastRequest = JsonDocument.Parse(handler.RequestBodies[2]);
        var messages = lastRequest.RootElement.GetProperty("messages").EnumerateArray().ToList();

        messages[^1].GetProperty("role").GetString().Should().Be("user");
        messages[^1].GetRawText().Should().Contain("The user accepted the edit you proposed (Bump x).");
        messages.Should().ContainSingle(m => m.GetProperty("role").GetString() == "tool")
            .Which.GetRawText().Should().Contain("not applied until they accept it");
    }
}
