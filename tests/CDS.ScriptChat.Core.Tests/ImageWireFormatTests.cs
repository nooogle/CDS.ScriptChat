using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.AI;

using OpenAI;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Shows what the real Anthropic and OpenAI SDKs send for an image, over a fake transport. It
/// proves what is sent, not how the live APIs answer.
/// </summary>
[TestClass]
[TestCategory("Images")]
public sealed class ImageWireFormatTests
{
    private const string ClaudeReply = """
        {
          "id": "msg_test", "type": "message", "role": "assistant", "model": "claude-opus-5-6",
          "content": [
            { "type": "thinking", "thinking": "", "signature": "c2lnbmF0dXJl" },
            { "type": "text", "text": "A part." }
          ],
          "stop_reason": "end_turn", "stop_sequence": null,
          "usage": { "input_tokens": 10, "output_tokens": 5 }
        }
        """;

    private const string OpenAIReply = """
        {
          "id": "chatcmpl-1", "object": "chat.completion", "created": 1700000000, "model": "gpt-6-sol",
          "choices": [ { "index": 0, "message": { "role": "assistant", "content": "A part." }, "finish_reason": "stop" } ],
          "usage": { "prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15 }
        }
        """;

    private static readonly string s_base64 = Convert.ToBase64String(TestImages.Png());

    [TestMethod]
    public async Task Claude_Image_IsSentAsABase64BlockBeforeTheText()
    {
        var handler = new RecordingHttpMessageHandler(ClaudeReply);
        await SendImageThenTextAsync(ClaudeClient(handler), messages: 1);

        using var request = JsonDocument.Parse(handler.RequestBodies.Single());
        var content = request.RootElement.GetProperty("messages")[0].GetProperty("content");

        content.GetArrayLength().Should().Be(2);
        content[0].GetProperty("type").GetString().Should().Be("image");
        var source = content[0].GetProperty("source");
        source.GetProperty("type").GetString().Should().Be("base64");
        source.GetProperty("media_type").GetString().Should().Be("image/png");
        source.GetProperty("data").GetString().Should().Be(s_base64);
        content[1].GetProperty("type").GetString().Should().Be("text");
    }

    [TestMethod]
    public async Task OpenAI_Image_IsSentAsADataUri()
    {
        var handler = new RecordingHttpMessageHandler(OpenAIReply);
        await SendImageThenTextAsync(OpenAIClient(handler), messages: 1);

        using var request = JsonDocument.Parse(handler.RequestBodies.Single());
        var content = request.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content");

        content[0].GetProperty("type").GetString().Should().Be("image_url");
        content[0].GetProperty("image_url").GetProperty("url").GetString().Should().Be($"data:image/png;base64,{s_base64}");
        content[1].GetProperty("type").GetString().Should().Be("text");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LaterMessage_RepeatsAnEarlierImageUnchanged(bool claude)
    {
        var reply = claude ? ClaudeReply : OpenAIReply;
        var handler = new RecordingHttpMessageHandler(reply, reply, reply);
        await SendImageThenTextAsync(claude ? ClaudeClient(handler) : OpenAIClient(handler), messages: 3);

        for (var i = 1; i < handler.RequestBodies.Count; i++)
        {
            var before = Messages(handler.RequestBodies[i - 1]);
            var after = Messages(handler.RequestBodies[i]);

            after.Take(before.Count).Should().Equal(before, "what has been sent is never changed (D38)");
            after.Should().ContainSingle(message => message.Contains(s_base64, StringComparison.Ordinal));
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task DescribedImage_IsSentAfterItsDescription_AndRepeatedUnchanged(bool claude)
    {
        var reply = claude ? ClaudeReply : OpenAIReply;
        var handler = new RecordingHttpMessageHandler(reply, reply);
        var session = new ScriptChatSession(claude ? ClaudeClient(handler) : OpenAIClient(handler));
        var image = new ScriptChatImage(TestImages.Png(), "image/png") { Description = "Slot 1" };

        await session.SendAsync("What is this?", "var x = 1;", [image], CancellationToken.None);
        await session.SendAsync("And now?", "var x = 1;");

        var first = Messages(handler.RequestBodies[0]);
        using var message = JsonDocument.Parse(first[^1]);
        var content = message.RootElement.GetProperty("content");
        content.EnumerateArray().Select(part => part.GetProperty("type").GetString())
            .Should().Equal("text", claude ? "image" : "image_url", "text");
        content[0].GetProperty("text").GetString().Should().EndWith("Slot 1");
        Messages(handler.RequestBodies[1]).Take(first.Count).Should().Equal(first, "what has been sent is never changed (D38)");
    }

    [TestMethod]
    public async Task Claude_AsksForPromptCaching_SoThatARepeatedImageCostsLess()
    {
        var handler = new RecordingHttpMessageHandler(ClaudeReply);
        await SendImageThenTextAsync(ClaudeClient(handler), messages: 1);

        using var request = JsonDocument.Parse(handler.RequestBodies.Single());
        var root = request.RootElement;

        var cacheControl = root.GetProperty("cache_control");
        cacheControl.GetProperty("type").GetString().Should().Be("ephemeral");
        cacheControl.TryGetProperty("ttl", out _).Should().BeFalse("the default is the shortest, 5 minutes");
        root.GetProperty("model").GetString().Should().Be("claude-opus-5-6");
        root.GetProperty("max_tokens").GetInt64().Should().Be(4321);
        root.GetProperty("tools").GetArrayLength().Should().Be(2);
        root.GetProperty("system")[0].GetProperty("text").GetString().Should().NotBeEmpty();
    }

    private static async Task SendImageThenTextAsync(IChatClient client, int messages)
    {
        var session = new ScriptChatSession(client);
        await session.SendAsync("What is this?", "var x = 1;", [TestImages.PngImage()], CancellationToken.None);

        for (var i = 1; i < messages; i++)
        {
            await session.SendAsync($"And {i}?", $"var x = {i};");
        }
    }

    private static List<string> Messages(string requestBody)
    {
        using var request = JsonDocument.Parse(requestBody);
        return [.. request.RootElement.GetProperty("messages").EnumerateArray().Select(m => m.GetRawText())];
    }

    private static IChatClient ClaudeClient(RecordingHttpMessageHandler handler) =>
        ScriptChatClientFactory.CreateClaudeClient(
            new ScriptChatClientOptions
            {
                Provider = ScriptChatProvider.Claude,
                ApiKey = "test-key",
                ModelId = "claude-opus-5-6",
                MaxOutputTokens = 4321,
            },
            handler);

    private static IChatClient OpenAIClient(RecordingHttpMessageHandler handler) =>
        new OpenAIClient(
            new ApiKeyCredential("test-key"),
            new OpenAIClientOptions { Transport = new HttpClientPipelineTransport(new HttpClient(handler)) })
        .GetChatClient("gpt-6-sol")
        .AsIChatClient();
}
