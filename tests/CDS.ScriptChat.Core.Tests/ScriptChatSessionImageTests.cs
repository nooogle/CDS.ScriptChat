using AwesomeAssertions;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("Images")]
public sealed class ScriptChatSessionImageTests
{
    private const string Script = "var x = 1;";

    [TestMethod]
    public async Task SendAsync_WithImages_PutsThemBeforeTheTextInTheUserMessage()
    {
        var client = new FakeChatClient(FakeChatClient.Text("A part."));
        var session = new ScriptChatSession(client);
        ScriptChatImage[] images = [TestImages.PngImage(), new(TestImages.Jpeg(), "image/jpeg")];

        await session.SendAsync("What is this?", Script, images, CancellationToken.None);

        var contents = client.ReceivedRequests.Single()[^1].Contents;
        contents.Should().HaveCount(3);
        contents.OfType<DataContent>().Select(c => c.MediaType).Should().Equal("image/png", "image/jpeg");
        contents[2].Should().BeOfType<TextContent>().Which.Text.Should().EndWith("What is this?");
    }

    [TestMethod]
    public async Task SendAsync_WithImages_RecordsThemOnTheUserTurnOnly()
    {
        var session = new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("A part.")));
        var images = new List<ScriptChatImage> { TestImages.PngImage() };

        await session.SendAsync("What is this?", Script, images, CancellationToken.None);
        images.Clear();

        session.Turns[0].Attachments.Should().ContainSingle();
        session.Turns[1].Attachments.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SendAsync_DescribedImage_PutsTheDescriptionJustBeforeThatImage()
    {
        var client = new FakeChatClient(FakeChatClient.Text("A part."));
        var session = new ScriptChatSession(client);
        var described = new ScriptChatImage(TestImages.Jpeg(), "image/jpeg") { Description = "Slot 1, 4096 x 3072, at quarter size" };

        await session.SendAsync("What is this?", Script, [TestImages.PngImage(), described], CancellationToken.None);

        var contents = client.ReceivedRequests.Single()[^1].Contents;
        contents.Should().HaveCount(4);
        contents[0].Should().BeOfType<DataContent>("an image without a description has nothing before it");
        contents[1].Should().BeOfType<TextContent>()
            .Which.Text.Should().Be("The application says this about the next image: Slot 1, 4096 x 3072, at quarter size");
        contents[2].Should().BeOfType<DataContent>().Which.MediaType.Should().Be("image/jpeg");
        contents[3].Should().BeOfType<TextContent>().Which.Text.Should().EndWith("What is this?");
    }

    [TestMethod]
    public async Task SendAsync_WithoutImages_SendsTextAlone()
    {
        var client = new FakeChatClient(FakeChatClient.Text("ok"));
        var session = new ScriptChatSession(client);

        await session.SendAsync("Why?", Script);

        client.ReceivedRequests.Single()[^1].Contents.Should().ContainSingle().Which.Should().BeOfType<TextContent>();
    }

    [TestMethod]
    public async Task SendAsync_MoreImagesThanAConversationMayHold_IsRefusedAndNothingIsSent()
    {
        var client = new FakeChatClient(FakeChatClient.Text("ok"));
        var session = new ScriptChatSession(client);
        var most = Enumerable.Repeat(TestImages.PngImage(), ScriptChatImageLimits.MaxImages).ToList();
        await session.SendAsync("First", Script, most, CancellationToken.None);

        var act = () => session.SendAsync("One more", Script, [TestImages.PngImage()], CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*20 images*");
        client.ReceivedRequests.Should().ContainSingle();
        session.Turns.Should().HaveCount(2);
    }

    [TestMethod]
    public async Task SendAsync_MoreBytesThanAConversationMayHold_IsRefused()
    {
        var session = new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("ok")));
        var large = TestImages.PngImage(ScriptChatImageLimits.MaxBytesPerImage);

        var act = () => session.SendAsync("Look", Script, [.. Enumerable.Repeat(large, 9)], CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*60 MB*");
    }

    [TestMethod]
    public async Task Reset_AfterImages_MakesRoomForMore()
    {
        var session = new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("ok"), FakeChatClient.Text("ok")));
        var most = Enumerable.Repeat(TestImages.PngImage(), ScriptChatImageLimits.MaxImages).ToList();
        await session.SendAsync("First", Script, most, CancellationToken.None);

        session.Reset();

        await session.SendAsync("Again", Script, most, CancellationToken.None);
        session.Turns[0].Attachments.Should().HaveCount(ScriptChatImageLimits.MaxImages);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Reset_WhileATurnIsInFlight_KeepsNothingOfIt(bool afterAnEarlierTurn)
    {
        var client = new FailingChatClient(null, [.. Enumerable.Repeat(FakeChatClient.Text("ok"), 3)]);
        var session = new ScriptChatSession(client);
        if (afterAnEarlierTurn)
        {
            await session.SendAsync("Earlier", Script);
        }

        client.BeforeReply = session.Reset;
        var most = Enumerable.Repeat(TestImages.PngImage(), ScriptChatImageLimits.MaxImages).ToList();
        await session.SendAsync("Secret", Script, most, CancellationToken.None);
        client.BeforeReply = null;
        session.Turns.Should().BeEmpty();

        await session.SendAsync("Fresh", Script, most, CancellationToken.None);

        client.Requests[^1].Select(m => m.Role).Should().Equal(ChatRole.System, ChatRole.User);
        client.Requests[^1][^1].Text.Should().Contain("Fresh").And.NotContain("Secret");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SendAsync_AfterAFailedOrCancelledMessage_SendsNothingOfItAgain(bool cancelled)
    {
        Exception failure = cancelled ? new OperationCanceledException() : new HttpRequestException("refused");
        var client = new FailingChatClient(failure, FakeChatClient.Text("ok"));
        var session = new ScriptChatSession(client);
        var act = () => session.SendAsync("Bad image", Script, [TestImages.PngImage()], CancellationToken.None);
        await act.Should().ThrowAsync<Exception>();

        await session.SendAsync("Just text", Script);

        var resent = client.Requests[^1];
        resent.Should().HaveCount(2, "a system prompt and the new message");
        resent.SelectMany(m => m.Contents).OfType<DataContent>().Should().BeEmpty();
        resent[^1].Text.Should().NotContain("Bad image");
        session.Turns.Select(t => t.Text).Should().Equal("Bad image", "Just text", "ok");
    }

    [TestMethod]
    public async Task SendAsync_FailedAfterADecision_TellsTheModelNextTime()
    {
        var edit = FakeChatClient.ToolCall("propose_script_edit", new() { ["newScript"] = "var x = 2;", ["summary"] = "Bump x" });
        var client = new FailingChatClient(null, edit, FakeChatClient.Text("Done."), FakeChatClient.Text("ok"));
        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", Script);
        session.SetEditDisposition(1, EditDisposition.Rejected);
        client.FailNext = new HttpRequestException("offline");
        var act = () => session.SendAsync("Lost", Script);
        await act.Should().ThrowAsync<HttpRequestException>();

        await session.SendAsync("Retry", Script);

        client.Requests[^1][^1].Text.Should().Contain("The user rejected the edit you proposed (Bump x).");
    }

    [TestMethod]
    public async Task SendAsync_WithImagesAndTraceAllowed_LogsOnlyCountAndBytes()
    {
        using var logs = new CapturingLoggerProvider();
        var image = new ScriptChatImage(TestImages.Png(1234), "image/png") { Description = "Secret slot" };
        var session = new ScriptChatSession(
            new FakeChatClient(FakeChatClient.Text("ok")),
            new ScriptChatSessionOptions { LoggerFactory = logs });

        await session.SendAsync("What is this?", Script, [image], CancellationToken.None);

        logs.Entries.Single(e => e.EventId.Name == "TurnImages").Message
            .Should().Contain("Images=1").And.Contain("ImageBytes=1234");
        var base64 = Convert.ToBase64String(image.Data.Span)[..12];
        logs.Entries.Should().NotContain(e => e.ToString().Contains(base64) || e.ToString().Contains("Secret slot"));
    }

    /// <summary>Fails one call when told to, and otherwise answers as <see cref="FakeChatClient"/> does.</summary>
    private sealed class FailingChatClient(Exception? failNext, params ChatResponse[] responses) : DelegatingChatClient(new FakeChatClient(responses))
    {
        public Exception? FailNext { get; set; } = failNext;

        public Action? BeforeReply { get; set; }

        public List<List<ChatMessage>> Requests { get; } = [];

        public override Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Requests.Add([.. messages]);
            BeforeReply?.Invoke();
            if (FailNext is { } failure)
            {
                FailNext = null;
                return Task.FromException<ChatResponse>(failure);
            }

            return base.GetResponseAsync(messages, options, cancellationToken);
        }
    }
}
