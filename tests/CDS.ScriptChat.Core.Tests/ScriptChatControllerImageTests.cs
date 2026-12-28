using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("Images")]
public sealed class ScriptChatControllerImageTests
{
    [TestMethod]
    public async Task Send_WithAnAttachment_SendsAndShowsItThenClearsTheList()
    {
        var client = new FakeChatClient(FakeChatClient.Text("A part."));
        using var controller = CreateController(client);
        var image = TestImages.PngImage();
        controller.AttachImage(image).Should().BeTrue();
        controller.InputText = "What is this?";

        await controller.SendAsync();

        client.ReceivedRequests.Single()[^1].Contents.OfType<DataContent>().Should().ContainSingle();
        controller.Transcript[0].Turn.Attachments.Should().Equal(image);
        controller.Attachments.Should().BeEmpty();
    }

    [TestMethod]
    public void RemoveAttachment_TakesOutOnlyThatOne()
    {
        using var controller = CreateController(new FakeChatClient());
        var kept = TestImages.PngImage();
        var removed = TestImages.PngImage();
        controller.AttachImage(kept);
        controller.AttachImage(removed);

        controller.RemoveAttachment(removed);

        controller.Attachments.Should().Equal(kept);
    }

    [TestMethod]
    public async Task Send_AttachmentButNoText_SaysThatAMessageIsNeeded()
    {
        using var controller = CreateController(new FakeChatClient());
        controller.AttachImage(TestImages.PngImage());

        (await controller.SendAsync()).Should().BeFalse();

        controller.StatusText.Should().Be("Type a message to go with the image.");
        controller.Attachments.Should().ContainSingle();
    }

    [TestMethod]
    public void AttachImage_OneTooMany_IsRefusedWithTheReason()
    {
        using var controller = CreateController(new FakeChatClient());
        for (var i = 0; i < ScriptChatImageLimits.MaxImages; i++)
        {
            controller.AttachImage(TestImages.PngImage()).Should().BeTrue();
        }

        controller.AttachImage(TestImages.PngImage()).Should().BeFalse();

        controller.Attachments.Should().HaveCount(ScriptChatImageLimits.MaxImages);
        controller.StatusText.Should().Contain("20 images");
    }

    [TestMethod]
    public async Task AttachImage_CountsImagesAlreadySent()
    {
        using var controller = CreateController(new FakeChatClient(FakeChatClient.Text("ok")));
        for (var i = 0; i < ScriptChatImageLimits.MaxImages; i++)
        {
            controller.AttachImage(TestImages.PngImage());
        }

        controller.InputText = "Look";
        await controller.SendAsync();

        controller.AttachImage(TestImages.PngImage()).Should().BeFalse();
        controller.StatusText.Should().Contain("new conversation");
    }

    [TestMethod]
    public async Task Send_AttachmentsNoLongerFitTheConversation_KeepsEverythingAndSaysWhy()
    {
        var client = new FakeChatClient(FakeChatClient.Text("ok"));
        var full = new ScriptChatSession(client);
        await full.SendAsync(
            "First", "", [.. Enumerable.Repeat(TestImages.PngImage(), ScriptChatImageLimits.MaxImages)], CancellationToken.None);
        using var controller = CreateController(new FakeChatClient());
        controller.AttachImage(TestImages.PngImage());
        controller.AttachSession(full);
        controller.InputText = "Look";

        (await controller.SendAsync()).Should().BeFalse();

        controller.StatusText.Should().Contain("20 images");
        controller.InputText.Should().Be("Look");
        controller.Attachments.Should().ContainSingle();
        client.ReceivedRequests.Should().ContainSingle();
    }

    [TestMethod]
    public async Task AttachImageAsync_ReadableImage_IsAttachedWithTheTypeOfItsBytes()
    {
        using var controller = CreateController(new FakeChatClient());

        (await controller.AttachImageAsync(() => Open(TestImages.WebP()))).Should().BeTrue();

        controller.Attachments.Single().MediaType.Should().Be("image/webp");
    }

    [TestMethod]
    public async Task AttachImageAsync_UnsupportedOrOversized_IsRefusedWithTheReason()
    {
        using var controller = CreateController(new FakeChatClient());

        (await controller.AttachImageAsync(() => Open(TestImages.Bmp()))).Should().BeFalse();
        controller.StatusText.Should().Contain("PNG, JPEG, GIF and WebP");

        (await controller.AttachImageAsync(() => Open(TestImages.Png(ScriptChatImageLimits.MaxBytesPerImage + 1)))).Should().BeFalse();
        controller.StatusText.Should().Contain("7.5 MB");
        controller.Attachments.Should().BeEmpty();
    }

    [TestMethod]
    public async Task AttachImageAsync_CannotBeRead_SaysSoAndLogsOnlyTheErrorType()
    {
        using var logs = new CapturingLoggerProvider();
        using var controller = CreateController(new FakeChatClient());
        controller.LoggerFactory = logs;

        (await controller.AttachImageAsync(() => throw new IOException("secret-path.png is locked"))).Should().BeFalse();

        controller.StatusText.Should().Contain("secret-path.png is locked");
        logs.Entries.Should().ContainSingle(e => e.EventId.Name == "ImageReadFailed").Which.Message.Should().Contain("IOException");
        logs.Entries.Should().NotContain(e => e.ToString().Contains("secret"));
    }

    [TestMethod]
    public async Task AttachImagesAsync_OneRefusedBeforeOneAdded_StillSaysWhy()
    {
        using var controller = CreateController(new FakeChatClient());

        var added = await controller.AttachImagesAsync([() => Open(TestImages.Bmp()), () => Open(TestImages.Png())]);

        added.Should().Be(1);
        controller.Attachments.Should().ContainSingle();
        controller.StatusText.Should().StartWith("Not attached: 1 of 2.").And.Contain("PNG, JPEG, GIF and WebP");
    }

    [TestMethod]
    public void AttachHostImage_AttachesWhatTheHostOffers()
    {
        using var controller = CreateController(new FakeChatClient());
        controller.CanAttachHostImage.Should().BeFalse();
        var image = TestImages.PngImage();
        controller.HostImageProvider = () => image;

        controller.CanAttachHostImage.Should().BeTrue();
        controller.AttachHostImage().Should().BeTrue();

        controller.Attachments.Should().Equal(image);
    }

    [TestMethod]
    public void AttachHostImage_HostHasNoneOrThrows_SaysSo()
    {
        using var controller = CreateController(new FakeChatClient());
        controller.HostImageProvider = () => null;

        controller.AttachHostImage().Should().BeFalse();
        controller.StatusText.Should().Be("There is no image to attach at the moment.");

        controller.HostImageProvider = () => throw new InvalidOperationException("camera offline");
        controller.AttachHostImage().Should().BeFalse();
        controller.StatusText.Should().Contain("camera offline");
    }

    [TestMethod]
    public async Task Send_Refused_PutsTheImagesBackAndSaysTheModelMayNotReadThem()
    {
        using var controller = CreateController(new ThrowingChatClient(HttpStatusCode.BadRequest));
        var image = TestImages.PngImage();
        controller.AttachImage(image);
        controller.InputText = "What is this?";

        await controller.SendAsync();

        controller.Transcript[^1].Turn.Text.Should().Contain("provider said no").And.Contain("may not be able to read images");
        controller.InputText.Should().Be("What is this?");
        controller.Attachments.Should().Equal(image);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest, false)]
    [DataRow(HttpStatusCode.TooManyRequests, true)]
    public async Task Send_FailsForAnotherReason_DoesNotBlameImages(HttpStatusCode status, bool withImage)
    {
        using var controller = CreateController(new ThrowingChatClient(status));
        if (withImage)
        {
            controller.AttachImage(TestImages.PngImage());
        }

        controller.InputText = "What is this?";

        await controller.SendAsync();

        controller.Transcript[^1].Turn.Text.Should().NotContain("read images");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Send_FailsAfterTheUserStartedSomethingElse_DoesNotAddTheOldImages(bool typed)
    {
        using var controller = CreateController(new ThrowingChatClient(HttpStatusCode.BadRequest));
        var newer = TestImages.PngImage();
        controller.AttachImage(TestImages.PngImage());
        controller.ScriptTextProvider = () =>
        {
            if (typed)
            {
                controller.InputText = "something else";
            }
            else
            {
                controller.AttachImage(newer);
            }

            return string.Empty;
        };
        controller.InputText = "What is this?";

        await controller.SendAsync();

        controller.Attachments.Should().Equal(typed ? [] : [newer]);
    }

    [TestMethod]
    public void Attaching_Logs_OnlyTypeAndSizes()
    {
        using var logs = new CapturingLoggerProvider();
        using var controller = CreateController(new FakeChatClient());
        controller.LoggerFactory = logs;

        controller.AttachImage(TestImages.PngImage(77));

        logs.Entries.Should().ContainSingle(e => e.EventId.Name == "ImageAttached")
            .Which.Message.Should().Contain("image/png").And.Contain("ByteLength=77");
    }

    private static Task<Stream> Open(byte[] data) => Task.FromResult<Stream>(new MemoryStream(data));

    private static ScriptChatController CreateController(IChatClient client)
    {
        var controller = new ScriptChatController { ScriptTextProvider = () => string.Empty };
        controller.AttachSession(new ScriptChatSession(client));
        return controller;
    }

    private sealed class ThrowingChatClient(HttpStatusCode status) : DelegatingChatClient(new FakeChatClient())
    {
        public override Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<ChatResponse>(new HttpRequestException("provider said no", inner: null, status));
    }
}
