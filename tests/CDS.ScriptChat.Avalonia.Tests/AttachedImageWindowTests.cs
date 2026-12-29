using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;

using AwesomeAssertions;

using CDS.ImageDisplay.Display;
using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Opening an attached image at full size, by every route and at any time, and what the window shows.</summary>
[TestClass]
[TestCategory("Images")]
public sealed class AttachedImageWindowTests
{
    private const string Sentence = "Original 4096 x 3000, 16-bit mono (CV_16UC1), shown here at quarter size and stretched to 8-bit. ";

    [TestMethod]
    [DataRow("picture", "Slot 1")]
    [DataRow("description", "Slot 1")]
    [DataRow("button", "Slot 1")]
    [DataRow("keyboard", "Slot 1")]
    [DataRow("picture", null)]
    [DataRow("button", null)]
    [DataRow("keyboard", null)]
    public Task WaitingImage_OpensByEveryRoute(string route, string? description) => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, description));
        await Ui.WaitUntilAsync(() => ThumbnailIsDrawn(harness.Panel));

        switch (route)
        {
            case "picture":
                harness.Window.Click(harness.Panel.All<ImageThumbnail>().Single());
                break;
            case "description":
                harness.Window.Click(harness.Panel.Find<TextBlock>("_descriptionText"));
                break;
            case "button":
                harness.Window.Click(OpenButton(harness));
                break;
            case "keyboard":
                harness.Panel.Find<Button>("_removeButton").Focus();
                harness.Window.Press(PhysicalKey.Tab);
                OpenButton(harness).IsFocused.Should().BeTrue();
                harness.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Ui.Settle();
                break;
        }

        var window = Opened(harness);
        await UntilShownAsync(window);
        window.IsDialog.Should().BeTrue();
        Description(window).IsVisible.Should().Be(description is not null);
        Description(window).Text.Should().Be(description);
        window.Close();
    });

    [TestMethod]
    [DataRow(false, DisplayName = "Click")]
    [DataRow(true, DisplayName = "Keyboard")]
    public Task SentImage_OpensFromTheConversation(bool keyboard) => Ui.RunAsync(async () =>
    {
        using var harness = await WithSentImageAsync("Slot 1");
        var picture = harness.Entries[0].Find<Button>("_pictureButton");

        if (keyboard)
        {
            picture.Focusable.Should().BeTrue();
            picture.Focus(NavigationMethod.Tab);
            harness.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Ui.Settle();
        }
        else
        {
            harness.Window.Click(harness.Entries[0].All<ImageThumbnail>().Single());
        }

        var window = Opened(harness);
        await UntilShownAsync(window);
        Description(window).Text.Should().Be("Slot 1");
        window.Close();
    });

    [TestMethod]
    public Task SentImage_ItsDescription_IsSelectedAndNotOpened() => Ui.RunAsync(async () =>
    {
        using var harness = await WithSentImageAsync("Slot 1 at half size");
        var text = harness.Entries[0].All<SelectableTextBlock>().Single(t => t.Text == "Slot 1 at half size");

        harness.Window.Click(text);
        harness.Window.Drag(harness.Window.PointIn(text, 1, 5), harness.Window.PointIn(text, text.Bounds.Width - 1, 5));

        text.SelectedText.Should().Contain("at half");
        harness.Window.OwnedWindows.Should().BeEmpty();
    });

    [TestMethod]
    public Task TurnInFlight_ImageCanBeOpenedButNotRemoved() => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        using var harness = PanelHarness.With(held);
        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, "Sent"));
        harness.Input.Focus();
        harness.Window.KeyTextInput("hello");
        harness.Window.Press(PhysicalKey.Enter);
        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, "Waiting"));
        Ui.Settle();

        AssertOpensButCannotBeRemoved(harness);
        harness.Window.Click(harness.Entries[0].Find<Button>("_pictureButton"));
        Opened(harness).Close();

        held.Release(FakeChatClient.Text("ok"));
        await Ui.WaitUntilAsync(() => harness.Panel.Find<Button>("_removeButton").IsEffectivelyEnabled);
    });

    [TestMethod]
    public Task EditAwaitingADecision_ImageCanBeOpenedButNotRemoved() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());
        await harness.AskAsync("Make it two");
        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, "Waiting"));
        Ui.Settle();

        AssertOpensButCannotBeRemoved(harness);

        harness.Window.Click(harness.Reject);
        harness.Panel.Find<Button>("_removeButton").IsEffectivelyEnabled.Should().BeTrue();
    });

    [TestMethod]
    [DataRow(false, DisplayName = "Attached before the session went")]
    [DataRow(true, DisplayName = "Attached after")]
    public Task NoSession_ImageCanBeOpenedButNotRemoved(bool attachAfter) => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        var image = Pictures.Image(60, 40, "Waiting");
        if (!attachAfter) { harness.Panel.Controller.AttachImage(image); }

        harness.Panel.AttachSession(null);
        if (attachAfter) { harness.Panel.Controller.AttachImage(image); }

        Ui.Settle();

        AssertOpensButCannotBeRemoved(harness);
        return Task.CompletedTask;
    });

    [TestMethod]
    [DataRow("spaces", DisplayName = "One paragraph")]
    [DataRow("lines", DisplayName = "Many short lines")]
    [DataRow("unbroken", DisplayName = "No spaces")]
    public Task LongDescription_IsCutShortWithAnEllipsisBesideTheThumbnail(string kind) => Ui.RunAsync(() =>
    {
        var description = kind switch
        {
            "spaces" => string.Concat(Enumerable.Repeat(Sentence, 5)),
            "lines" => string.Join('\n', Enumerable.Range(1, 50)),
            _ => new string('w', 500),
        };
        using var harness = PanelHarness.WithReplies(1);

        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, description));
        Ui.Settle();

        var text = harness.Panel.Find<TextBlock>("_descriptionText");
        var lines = text.TextLayout.TextLines;
        lines.Should().HaveCount(3);
        lines[^1].HasCollapsed.Should().BeTrue("it ends in an ellipsis");
        text.Bounds.Height.Should().BeLessThan(60);
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ShortDescription_IsShownWhole() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);

        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, "one\ntwo"));
        Ui.Settle();

        var text = harness.Panel.Find<TextBlock>("_descriptionText");
        text.Text.Should().Be("one two");
        text.TextLayout.TextLines.Should().NotContain(line => line.HasCollapsed);
        return Task.CompletedTask;
    });

    [TestMethod]
    [DataRow("one\ntwo\r\nthree", DisplayName = "Line breaks")]
    [DataRow("# Slot *1* & <b>2</b> [a](https://example.com)", DisplayName = "Markdown")]
    public Task Window_ShowsTheDescriptionAsPlainText(string description) => Ui.RunAsync(() =>
    {
        var window = Open(Pictures.Image(30, 20, description));

        Description(window).Text.Should().Be(description);
        window.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Window_VeryLongDescription_IsWholeSelectableAndScrolls() => Ui.RunAsync(async () =>
    {
        var description = string.Concat(Enumerable.Repeat("画像は縮小", 4_000)) + "end";
        var window = Open(Pictures.Image(30, 20, description));

        var box = Description(window);
        box.IsFocused.Should().BeTrue("the keyboard can scroll it straight away");
        box.IsReadOnly.Should().BeTrue();
        var scroller = box.All<ScrollViewer>().Single();
        scroller.Offset.Y.Should().Be(0);
        scroller.Extent.Height.Should().BeGreaterThan(10 * scroller.Viewport.Height);
        scroller.Extent.Width.Should().BeLessThanOrEqualTo(scroller.Viewport.Width, "it wraps");

        window.MouseWheel(window.PointIn(box, 50, 50), new Vector(0, -1));
        Ui.Settle();
        scroller.Offset.Y.Should().BeGreaterThan(0);

        window.Press(PhysicalKey.A, Ui.CommandKey);
        window.Press(PhysicalKey.C, Ui.CommandKey);
        (await window.Clipboard!.TryGetTextAsync()).Should().Be(description);
        window.KeyTextInput("typed");
        box.Text.Should().Be(description);
        window.Close();
    });

    [TestMethod]
    public Task Window_PalettePng_ShowsEveryPixelAsItIsSent() => Ui.RunAsync(async () =>
    {
        var window = Open(new ScriptChatImage(Pictures.PalettePng, "image/png"));
        await UntilShownAsync(window);

        var panel = Panel(window);
        panel.ImageSize.Should().Be(new System.Drawing.Size(8, 8));
        Pixel(panel, 0, 0).Should().Be((200, 30, 90, 255));
        Pixel(panel, 7, 0).Should().Be((10, 180, 60, 255));
        Pixel(panel, 3, 7).Should().Be((20, 70, 220, 255));
        Pixel(panel, 4, 4).Should().Be((240, 200, 0, 255));
        window.Close();
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Window_OpensAtFullSizeFittedAndFollowsTheWindow(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        var window = Open(Pictures.Image(1500, 1000));
        await UntilShownAsync(window);

        // Larger than a thumbnail is ever kept.
        Panel(window).ImageSize.Should().Be(new System.Drawing.Size(1500, 1000));
        AssertFitted(Panel(window));
        Description(window).IsEffectivelyVisible.Should().BeFalse();
        window.Find<GridSplitter>("_splitter").IsEffectivelyVisible.Should().BeFalse();
        window.PointIn(window.Find<Button>("_fitButton"), 0, 0).Y.Should().BeLessThan(
            window.PointIn(Panel(window), 0, Panel(window).Bounds.Height).Y + 20, "the image has all of the space");

        window.Width -= 200;
        Ui.Settle();
        AssertFitted(Panel(window));
        window.Close();
    });

    [TestMethod]
    public Task Window_WheelZooms_AndTheButtonsResetIt() => Ui.RunAsync(async () =>
    {
        var window = Open(Pictures.Image(1500, 1000, "Slot 1"));
        await UntilShownAsync(window);
        var panel = Panel(window);
        var fitted = panel.PaintRect.Width;

        window.MouseWheel(window.PointIn(panel, 50, 50), new Vector(0, 1));
        Ui.Settle();
        panel.PaintRect.Width.Should().BeGreaterThan(fitted);

        window.Click(window.Find<Button>("_actualSizeButton"));
        panel.PaintRect.Width.Should().Be(1500);

        window.Click(window.Find<Button>("_fitButton"));
        AssertFitted(panel);
        window.Height += 100;
        Ui.Settle();
        AssertFitted(panel);
        window.Close();
    });

    [TestMethod]
    public Task Window_ClickedThenDragged_OnlyTheDragMovesThePicture() => Ui.RunAsync(async () =>
    {
        var window = Open(Pictures.Image(600, 400));
        await UntilShownAsync(window);
        var panel = Panel(window);

        window.Click(panel);
        window.Width -= 100;
        Ui.Settle();
        AssertFitted(panel);

        var before = panel.PaintRect;
        window.Drag(window.PointIn(panel, 50, 100), window.PointIn(panel, 80, 116));
        panel.PaintRect.X.Should().BeApproximately(before.X + 30, 1);
        panel.PaintRect.Y.Should().BeApproximately(before.Y + 16, 1);
        panel.PaintRect.Size.Should().Be(before.Size);
        window.Close();
    });

    [TestMethod]
    public Task Window_SplitterDragged_GivesTheDescriptionMoreRoom() => Ui.RunAsync(async () =>
    {
        var window = Open(Pictures.Image(600, 400, "Slot 1"));
        await UntilShownAsync(window);
        var splitter = window.Find<GridSplitter>("_splitter");
        var before = Description(window).Bounds.Height;
        window.PointIn(Panel(window), 0, 0).Y.Should().BeLessThan(window.PointIn(splitter, 0, 0).Y);

        var from = window.PointIn(splitter, 100, 3);
        window.Drag(from, from - new Point(0, 80));

        Description(window).Bounds.Height.Should().BeApproximately(before + 80, 2);
        AssertFitted(Panel(window));
        window.Close();
    });

    [TestMethod]
    public Task Window_TransparentPixels_AreShownOnWhite() => Ui.RunAsync(dark: true, fluent2: false, test: async () =>
    {
        using var empty = new RenderTargetBitmap(new PixelSize(300, 300));
        using var stream = new MemoryStream();
        empty.Save(stream, new PngBitmapEncoderOptions());
        var window = Open(new ScriptChatImage(stream.ToArray(), "image/png"));
        await UntilShownAsync(window);

        using var frame = window.CaptureRenderedFrame()!;
        var at = window.PointIn(Panel(window), Panel(window).Bounds.Width / 2, Panel(window).Bounds.Height / 2);
        ColourAt(frame, (int)at.X, (int)at.Y).Should().Be(Colors.White);
        window.Close();
    });

    [TestMethod]
    [DataRow(false, DisplayName = "Damaged")]
    [DataRow(true, DisplayName = "Too many pixels")]
    public Task Window_ImageThatCannotBeDrawn_SaysSoAndKeepsTheDescription(bool huge) => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        var data = huge ? Pictures.HugePng() : Pictures.Png(30, 20)[..40];
        harness.Panel.Controller.AttachImage(new ScriptChatImage(data, "image/png") { Description = "Slot 1" });
        await Ui.WaitUntilAsync(() => harness.Panel.Shows("No preview"));

        harness.Window.Click(harness.Panel.All<ImageThumbnail>().Single());
        var window = Opened(harness);
        await Ui.WaitUntilAsync(() => window.Shows("No preview"));

        Panel(window).IsVisible.Should().BeFalse();
        window.Find<Button>("_fitButton").IsEnabled.Should().BeFalse();
        window.Find<Button>("_actualSizeButton").IsEnabled.Should().BeFalse();
        Description(window).Text.Should().Be("Slot 1");
        window.Close();
    });

    [TestMethod]
    [DataRow(null, DisplayName = "No description")]
    [DataRow("Slot 1", DisplayName = "Description selected")]
    public Task Escape_ClosesTheWindow(string? description) => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.OpenImage(Pictures.Image(30, 20, description));
        Ui.Settle();
        var window = Opened(harness);
        window.Press(PhysicalKey.A, Ui.CommandKey);

        // Only pressed, because the window has gone by the time the key comes up.
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Ui.Settle();

        harness.Window.OwnedWindows.Should().BeEmpty();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ClosedWhileTheImageIsDecoded_KeepsNothingAndDoesNotThrow() => Ui.RunAsync(async () =>
    {
        // Held up by another decode, so that it always closes before its own.
        using var release = new ManualResetEventSlim();
        var other = ImageDecoder.UseAsync(Pictures.Image(30, 20), _ => release.Wait(TimeSpan.FromSeconds(20)), CancellationToken.None);
        var window = Open(Pictures.Image(3000, 3000, "Slot 1"));
        var panel = Panel(window);

        window.Close();
        release.Set();
        (await other).Should().BeTrue();
        await ImageDecoder.UseAsync(Pictures.Image(30, 20), _ => true, CancellationToken.None);
        Ui.Settle();

        panel.ImageSize.IsEmpty.Should().BeTrue();
    });

    [TestMethod]
    public Task ClosedAfterTheImageIsShown_LetsGoOfIt() => Ui.RunAsync(async () =>
    {
        var window = Open(Pictures.Image(600, 400));
        await UntilShownAsync(window);

        window.Close();

        Panel(window).ImageSize.IsEmpty.Should().BeTrue();
    });

    [TestMethod]
    public Task Decoder_WhenMemoryRunsOut_GivesNothingAndStillDecodesTheNext() => Ui.RunAsync(async () =>
    {
        Bitmap? decoded = null;

        var failed = await ImageDecoder.UseAsync<string>(
            Pictures.Image(30, 20),
            picture =>
            {
                decoded = picture;
                throw new OutOfMemoryException();
            },
            CancellationToken.None);

        failed.Should().BeNull();
        ((Func<PixelSize>)(() => decoded!.PixelSize)).Should().Throw<ObjectDisposedException>();
        (await ImageDecoder.UseAsync(Pictures.Image(30, 20), picture => picture.PixelSize.Width, CancellationToken.None)).Should().Be(30);
    });

    [TestMethod]
    public Task Decoder_NoLongerWanted_DoesNotDecode() => Ui.RunAsync(async () =>
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        (await ImageDecoder.DecodeThumbnailAsync(Pictures.Image(30, 20), cancelled.Token)).Should().BeNull();
    });

    [TestMethod]
    public Task OwnerHidden_ClosesTheWindow() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.OpenImage(Pictures.Image(30, 20));
        Ui.Settle();
        var closed = false;
        Opened(harness).Closed += (_, _) => closed = true;

        harness.Window.Hide();
        Ui.Settle();

        closed.Should().BeTrue();
        harness.Window.Show();
        Ui.Settle();
        harness.Window.IsEnabled.Should().BeTrue();
        harness.Panel.OpenImage(Pictures.Image(30, 20));
        Opened(harness).Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task PanelWithNoOwnerWindow_StillOpensOneAtATime() => Ui.RunAsync(async () =>
    {
        // The headless platform cannot embed a panel in another kind of app, but this takes the same path.
        using var panel = new ScriptChatPanel();

        panel.OpenImage(Pictures.Image(30, 20, "first"));
        var first = panel.ImageWindow!;
        await UntilShownAsync(first);
        first.IsDialog.Should().BeFalse();
        panel.OpenImage(Pictures.Image(30, 20, "second"));
        var second = panel.ImageWindow!;

        first.IsVisible.Should().BeFalse();
        Description(second).Text.Should().Be("second");
        panel.Dispose();
        second.IsVisible.Should().BeFalse();
        panel.ImageWindow.Should().BeNull();
    });

    [TestMethod]
    public Task PanelDisposed_ClosesTheWindow() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.OpenImage(Pictures.Image(30, 20));
        Ui.Settle();

        harness.Panel.Dispose();
        Ui.Settle();

        harness.Window.OwnedWindows.Should().BeEmpty();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Window_TakesTheThemeThePanelIsIn() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatPanel();
        var owner = Ui.Show(new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = panel });

        panel.OpenImage(Pictures.Image(30, 20));

        panel.ImageWindow!.ActualThemeVariant.Should().Be(ThemeVariant.Dark);
        owner.Close();
        return Task.CompletedTask;
    });

    private static void AssertOpensButCannotBeRemoved(PanelHarness harness)
    {
        harness.Panel.Find<Button>("_removeButton").IsEffectivelyEnabled.Should().BeFalse();
        harness.Window.Click(harness.Panel.Find<Button>("_removeButton"));
        harness.Panel.Controller.Attachments.Should().ContainSingle();

        Control[] routes = [harness.Panel.Find<TextBlock>("_descriptionText"), OpenButton(harness)];
        foreach (var route in routes)
        {
            harness.Window.Click(route);
            var window = Opened(harness);
            Description(window).Text.Should().Be("Waiting");
            window.Close();
            Ui.Settle();
        }
    }

    private static async Task<PanelHarness> WithSentImageAsync(string description)
    {
        var harness = PanelHarness.WithReplies(1);
        harness.Panel.Controller.AttachImage(Pictures.Image(60, 40, description));
        await harness.AskAsync("What is this?");
        await Ui.WaitUntilAsync(() => ThumbnailIsDrawn(harness.Entries[0]));
        return harness;
    }

    private static AttachedImageWindow Open(ScriptChatImage image)
    {
        var window = new AttachedImageWindow();
        window.ShowImage(image);
        window.Show();
        Ui.Settle();
        return window;
    }

    private static Task UntilShownAsync(AttachedImageWindow window) =>
        Ui.WaitUntilAsync(() => Panel(window) is { IsEffectivelyVisible: true, PaintRect.Width: > 0 });

    private static bool ThumbnailIsDrawn(Visual root) =>
        root.All<ImageThumbnail>().Single().All<Image>().Single().Source is not null;

    private static AttachedImageWindow Opened(PanelHarness harness) =>
        harness.Window.OwnedWindows.OfType<AttachedImageWindow>().Single();

    private static Button OpenButton(PanelHarness harness) => harness.Panel.Find<Button>("_openButton");

    private static BitmapDisplayPanel Panel(AttachedImageWindow window) => window.Find<BitmapDisplayPanel>("_imagePanel");

    private static TextBox Description(AttachedImageWindow window) => window.Find<TextBox>("_descriptionTextBox");

    private static (int Red, int Green, int Blue, int Alpha) Pixel(BitmapDisplayPanel panel, int x, int y)
    {
        panel.TryGetPixel(x, y, out var pixel).Should().BeTrue();
        return (pixel.Red, pixel.Green, pixel.Blue, pixel.Alpha);
    }

    private static Color ColourAt(Bitmap frame, int x, int y)
    {
        using var pixel = new WriteableBitmap(new PixelSize(1, 1), new Vector(96, 96), global::Avalonia.Platform.PixelFormats.Bgra8888);
        using var locked = pixel.Lock();
        frame.CopyPixels(new PixelRect(x, y, 1, 1), locked.Address, 4, 4);
        return Color.FromUInt32((uint)System.Runtime.InteropServices.Marshal.ReadInt32(locked.Address));
    }

    private static void AssertFitted(BitmapDisplayPanel panel)
    {
        var fit = Math.Min(panel.Bounds.Width / panel.ImageSize.Width, panel.Bounds.Height / panel.ImageSize.Height);
        panel.PaintRect.Width.Should().BeApproximately(panel.ImageSize.Width * fit, 1);
        panel.PaintRect.Height.Should().BeApproximately(panel.ImageSize.Height * fit, 1);
        panel.PaintRect.Center.X.Should().BeApproximately(panel.Bounds.Width / 2, 1);
        panel.PaintRect.Center.Y.Should().BeApproximately(panel.Bounds.Height / 2, 1);
    }
}
