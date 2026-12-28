using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Attaching images by every route, seeing and removing them, and seeing what was sent.</summary>
[TestClass]
[TestCategory("Images")]
public sealed class ImageAttachmentTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task ChosenFile_IsShownSentAndKeptInTheTranscript(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var folder = new TemporaryFolder();
        var client = new FakeChatClient(FakeChatClient.Text("A part."));
        using var harness = PanelHarness.With(client);
        var file = await folder.AddAsync(harness.Window, "part.png", Pictures.Png(300, 200));
        harness.Panel.FilePicker = () => Task.FromResult<IReadOnlyList<IStorageItem>>([file]);

        harness.Window.Click(harness.Panel.Find<Button>("_attachButton"));
        await Ui.WaitUntilAsync(() => ShownPictures(harness).Count == 1);
        harness.Input.IsFocused.Should().BeTrue();

        await harness.AskAsync("What is this?");
        await Ui.WaitUntilAsync(() => ShownPictures(harness.Entries[0]).Count == 1);

        client.ReceivedRequests.Single()[^1].Contents.OfType<DataContent>().Should().ContainSingle();
        harness.Panel.Controller.Attachments.Should().BeEmpty();
        ShownPictures(harness).Should().ContainSingle("it has moved from the input area to the transcript");
        ShownPictures(harness.Entries[1]).Should().BeEmpty();
    });

    [TestMethod]
    public Task DescribedImage_ShowsWhatTheModelIsTold_BeforeAndAfterSending() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.HostImageProvider = () =>
            new ScriptChatImage(Pictures.Png(30, 20), "image/png") { Description = "Slot 1, at half size" };
        Ui.Settle();

        harness.Window.Click(harness.Panel.Find<Button>("_attachHostImageButton"));
        Ui.Settle();
        harness.Panel.Shows("Slot 1, at half size").Should().BeTrue("the user sees everything that will be sent");

        await harness.AskAsync("What is this?");

        harness.Entries[0].Shows("Slot 1, at half size").Should().BeTrue();
    });

    [TestMethod]
    public Task RemoveButton_TakesOutItsOwnImage() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        var first = Pictures.Image(40, 40);
        var second = Pictures.Image(40, 40);
        harness.Panel.Controller.AttachImage(first);
        harness.Panel.Controller.AttachImage(second);
        await Ui.WaitUntilAsync(() => ShownPictures(harness).Count == 2);

        harness.Window.Click(harness.Panel.All<Button>().First(b => b.Name == "_removeButton"));

        harness.Panel.Controller.Attachments.Should().Equal(second);
    });

    [TestMethod]
    public Task Paste_Bitmap_IsAttachedAsPng() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        using var bitmap = new Bitmap(new MemoryStream(Pictures.Png(30, 20)));
        await harness.Window.Clipboard!.SetBitmapAsync(bitmap);

        Paste(harness);
        await Ui.WaitUntilAsync(() => harness.Panel.Controller.Attachments.Count == 1);

        harness.Panel.Controller.Attachments.Single().MediaType.Should().Be("image/png");
        harness.Input.Text.Should().BeNullOrEmpty();
    });

    [TestMethod]
    public Task Paste_FileWithItsNameAsText_AttachesTheFileAndNotTheName() => Ui.RunAsync(async () =>
    {
        using var folder = new TemporaryFolder();
        using var harness = PanelHarness.WithReplies(1);
        var item = new DataTransferItem();
        item.SetFile(await folder.AddAsync(harness.Window, "part.png", Pictures.Png(30, 20)));
        item.SetText("part.png");
        await SetClipboardAsync(harness, item);

        Paste(harness);
        await Ui.WaitUntilAsync(() => harness.Panel.Controller.Attachments.Count == 1);

        harness.Input.Text.Should().BeNullOrEmpty();
    });

    [TestMethod]
    public Task Paste_TextWithAPictureOfIt_PastesOnlyTheText() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        using var bitmap = new Bitmap(new MemoryStream(Pictures.Png(30, 20)));
        var item = new DataTransferItem();
        item.SetText("cells from a spreadsheet");
        item.SetBitmap(bitmap);
        await SetClipboardAsync(harness, item);

        Paste(harness);
        await Ui.WaitUntilAsync(() => harness.Input.Text == "cells from a spreadsheet");

        harness.Panel.Controller.Attachments.Should().BeEmpty();
    });

    [TestMethod]
    public Task Drop_Files_AttachesThoseItCanAndSaysWhyNotForTheOther() => Ui.RunAsync(async () =>
    {
        using var folder = new TemporaryFolder();
        using var harness = PanelHarness.WithReplies(1);
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile(await folder.AddAsync(harness.Window, "part.png", Pictures.Png(30, 20))));
        data.Add(DataTransferItem.CreateFile(await folder.AddAsync(harness.Window, "notes.txt", [.. "hello there"u8])));

        Drop(harness, data).Should().Be(DragDropEffects.Copy);
        await Ui.WaitUntilAsync(() => harness.Status.Contains("PNG, JPEG, GIF and WebP", StringComparison.Ordinal));

        harness.Panel.Controller.Attachments.Should().ContainSingle();
    });

    [TestMethod]
    public Task Drop_WhileATurnIsInFlight_IsNotAccepted() => Ui.RunAsync(async () =>
    {
        using var folder = new TemporaryFolder();
        var held = new HeldChatClient();
        using var harness = PanelHarness.With(held);
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile(await folder.AddAsync(harness.Window, "part.png", Pictures.Png(30, 20))));
        harness.Input.Focus();
        harness.Window.KeyTextInput("hello");
        harness.Window.Press(PhysicalKey.Enter);

        Drop(harness, data).Should().Be(DragDropEffects.None);

        harness.Panel.Controller.Attachments.Should().BeEmpty();
        held.Release(FakeChatClient.Text("ok"));
        await Ui.WaitUntilAsync(() => !harness.Panel.Controller.IsSending);
    });

    [TestMethod]
    public Task FilePicker_Fails_SaysSoOnTheStatusLine() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.FilePicker = () => throw new InvalidOperationException("no dialog here");

        harness.Window.Click(harness.Panel.Find<Button>("_attachButton"));

        await Ui.WaitUntilAsync(() => harness.Status.Contains("no dialog here", StringComparison.Ordinal));
    });

    [TestMethod]
    public Task HostImageButton_IsShownOnlyWhenTheHostOffersImages() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        var button = harness.Panel.Find<Button>("_attachHostImageButton");
        button.IsVisible.Should().BeFalse();

        harness.Panel.HostImageProvider = () => Pictures.Image(30, 20);
        Ui.Settle();
        button.IsVisible.Should().BeTrue();
        harness.Window.Click(button);

        harness.Panel.Controller.Attachments.Should().ContainSingle();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ImageThatCannotBeDrawn_SaysSo() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);

        harness.Panel.Controller.AttachImage(TestImages.PngImage());

        await Ui.WaitUntilAsync(() => harness.Panel.Shows("No preview"));
    });

    [TestMethod]
    public Task ImageWithTooManyPixels_IsAttachedButNotDecoded() => Ui.RunAsync(async () =>
    {
        // Only the header says that it is huge.
        using var harness = PanelHarness.WithReplies(1);
        var huge = Pictures.Png(30, 20);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(16), 30_000);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(20), 30_000);

        harness.Panel.Controller.AttachImage(new ScriptChatImage(huge, "image/png")).Should().BeTrue();

        await Ui.WaitUntilAsync(() => harness.Panel.Shows("No preview"));
        ImageThumbnail.CanDecode(harness.Panel.Controller.Attachments[0]).Should().BeFalse();
        ImageThumbnail.CanDecode(Pictures.Image(30, 20)).Should().BeTrue();
    });

    [TestMethod]
    public Task Paste_ThenEnterBeforeTheClipboardAnswers_DoesNotSendWithoutTheImage() => Ui.RunAsync(async () =>
    {
        var client = new FakeChatClient(FakeChatClient.Text("ok"));
        using var folder = new TemporaryFolder();
        using var harness = PanelHarness.With(client);
        var file = await folder.AddAsync(harness.Window, "part.png", Pictures.Png(30, 20));
        await harness.Window.Clipboard!.SetTextAsync("part.png");
        var clipboard = new TaskCompletionSource<IStorageItem[]?>();
        harness.Panel.ClipboardFiles = _ => clipboard.Task;
        harness.Input.Focus();
        harness.Window.KeyTextInput("What is this?");

        Paste(harness);
        harness.Window.Press(PhysicalKey.Enter);
        client.ReceivedRequests.Should().BeEmpty();
        clipboard.SetResult([file]);
        await Ui.WaitUntilAsync(() => harness.Panel.Controller.Attachments.Count == 1);

        harness.Input.Text.Should().Be("What is this?");
        client.ReceivedRequests.Should().BeEmpty();
    });

    [TestMethod]
    public Task Paste_ClipboardCannotBeCheckedForImages_StillPastesText() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.Window.Clipboard!.SetTextAsync("plain text");
        harness.Panel.ClipboardFiles = _ => throw new TimeoutException("locked by another app");

        Paste(harness);
        await Ui.WaitUntilAsync(() => harness.Input.Text == "plain text");

        harness.Status.Should().NotContain("image");
    });

    [TestMethod]
    public Task ManyLargeImages_StayInsideANarrowPanel() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        for (var i = 0; i < 12; i++)
        {
            harness.Panel.Controller.AttachImage(Pictures.Image(1200, 300));
        }

        await harness.AskAsync("Look");
        await Ui.WaitUntilAsync(() => ShownPictures(harness.Entries[0]).Count == 12);

        foreach (var picture in ShownPictures(harness.Entries[0]))
        {
            harness.Window.PointIn(picture, picture.Bounds.Width, 0).X.Should().BeLessThanOrEqualTo(harness.Window.Width);
        }
    });

    [TestMethod]
    public Task TurnWithImage_WhenAtTheEnd_IsFollowedOnceItIsDrawn() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall));
        harness.Panel.Controller.AttachImage(Pictures.Image(300, 300));

        await harness.AskAsync("Look");
        await Ui.WaitUntilAsync(() => ShownPictures(harness.Entries[0]).Count == 1);

        harness.DistanceFromEnd.Should().BeLessThan(2);
    });

    private static List<Image> ShownPictures(PanelHarness harness) => ShownPictures(harness.Panel);

    private static List<Image> ShownPictures(Visual root) =>
        [.. root.All<Image>().Where(image => image is { Source: not null, IsEffectivelyVisible: true })];

    private static void Paste(PanelHarness harness)
    {
        harness.Input.Focus();
        harness.Window.Press(PhysicalKey.V, Ui.CommandKey);
    }

    private static async Task SetClipboardAsync(PanelHarness harness, DataTransferItem item)
    {
        var data = new DataTransfer();
        data.Add(item);
        await harness.Window.Clipboard!.SetDataAsync(data);
    }

    /// <summary>Drags something onto the transcript and drops it.</summary>
    /// <returns>What the panel said it would do with it.</returns>
    private static DragDropEffects Drop(PanelHarness harness, IDataTransfer data)
    {
        var effects = DragDropEffects.None;
        harness.Window.AddHandler(DragDrop.DragOverEvent, (_, e) => effects = e.DragEffects, handledEventsToo: true);
        var point = harness.Window.PointIn(harness.Scroller, 50, 50);

        harness.Window.DragDrop(point, RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        harness.Window.DragDrop(point, RawDragEventType.DragOver, data, DragDropEffects.Copy);
        harness.Window.DragDrop(point, RawDragEventType.Drop, data, DragDropEffects.Copy);
        Ui.Settle();
        return effects;
    }
}
