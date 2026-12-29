using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

using AwesomeAssertions;

using CDS.ImageDisplay.WinForms.BitmapDisplay;
using CDS.Markdown;
using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.WinForms.Tests;

/// <summary>
/// Attaching images by every route, seeing and removing them, and seeing what was sent. The
/// clipboard and the file dialogue are always replaced, so the user's own are never touched.
/// </summary>
[TestClass]
[TestCategory("Images")]
public sealed class ImageAttachmentTests
{
    private const int WmChar = 0x0102;
    private const int WmPaste = 0x0302;
    private const int CtrlV = 0x16;

    // Sent straight to a control, because Windows sends real ones to whatever is under the mouse.
    private const int WmMouseMove = 0x0200;
    private const int WmLeftButtonDown = 0x0201;
    private const int WmLeftButtonUp = 0x0202;
    private const int WmRightButtonDown = 0x0204;
    private const int WmRightButtonUp = 0x0205;
    private const int WmMouseWheel = 0x020A;

    private readonly FakeChatClient _client = new(FakeChatClient.Text("A part."));
    private DirectoryInfo _folder = null!;
    private ScriptChatPanel _panel = null!;
    private Form _form = null!;
    private SynchronizationContext? _previousContext;

    [TestInitialize]
    public void ShowPanel()
    {
        // Otherwise DoEvents takes the context away again whenever it returns, because no message
        // loop is running, and the next await would resume on another thread. An app has one.
        _previousContext = SynchronizationContext.Current;
        WindowsFormsSynchronizationContext.AutoInstall = false;
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        _folder = Directory.CreateTempSubdirectory("CDS.ScriptChat.Tests.");
        _panel = new ScriptChatPanel
        {
            Dock = DockStyle.Fill,
            ScriptTextProvider = () => "var x = 1;",
            ClipboardReader = () => null,
            FilePicker = () => [],
        };
        _panel.AttachSession(new ScriptChatSession(_client));
        _form = new Form
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-20_000, -20_000),
            ClientSize = new Size(420, 560),
        };
        _form.Controls.Add(_panel);
        _form.Show();
    }

    [TestCleanup]
    public void Close()
    {
        _form.Dispose();
        _folder.Delete(recursive: true);
        SynchronizationContext.SetSynchronizationContext(_previousContext);
        WindowsFormsSynchronizationContext.AutoInstall = true;
    }

    [TestMethod]
    public async Task ChosenFile_IsShownSentAndNamedInTheTranscript()
    {
        var path = AddFile("part.png", Pictures.Encode(300, 200, ImageFormat.Png));
        _panel.FilePicker = () => [path];

        Find<Button>("_attachButton").PerformClick();
        WaitUntil(() => Views.Count == 1 && Views[0].Picture is not null);
        Find<TextBox>("_inputTextBox").Text = "What is this?";
        await _panel.SendCurrentInputAsync();

        _client.ReceivedRequests.Single()[^1].Contents.OfType<DataContent>().Should().ContainSingle();
        Views.Should().BeEmpty();
        Transcript.Should().Contain("[Image: PNG, 1 KB]").And.NotContain("part.png");
    }

    [TestMethod]
    public async Task DescribedImage_ShowsExactlyWhatTheModelIsTold_BeforeAndAfterSending()
    {
        // Markdown and mnemonic characters would be lost if it were shown as anything but plain text.
        const string Description = "Slot *1* & <b>2</b>, at half_size_";
        _panel.HostImageProvider = () => Pictures.Image(30, 20, Description);

        Find<Button>("_attachHostImageButton").PerformClick();
        var label = Find<Label>("_descriptionLabel");
        label.Visible.Should().BeTrue();
        label.Text.Should().Be(Description);
        label.UseMnemonic.Should().BeFalse();

        Find<TextBox>("_inputTextBox").Text = "What is this?";
        await _panel.SendCurrentInputAsync();

        Transcript.Should().Contain("] " + Description);
        Transcript.IndexOf(Description, StringComparison.Ordinal)
            .Should().BeLessThan(Transcript.IndexOf("What is this?", StringComparison.Ordinal));
    }

    [TestMethod]
    public void LongDescription_IsClippedBesideTheImage()
    {
        var description = string.Join(' ', Enumerable.Repeat("Values were scaled linearly.", 12));
        _panel.Controller.AttachImage(Pictures.Image(30, 20, description));
        Application.DoEvents();

        var label = Find<Label>("_descriptionLabel");
        label.Text.Should().Be(description);
        label.Height.Should().BeLessThanOrEqualTo(label.MaximumSize.Height);
    }

    [TestMethod]
    public void DescriptionThatFits_IsDrawnAsItIs()
    {
        _panel.Controller.AttachImage(Pictures.Image(30, 20, "one\ntwo"));
        Application.DoEvents();

        Find<ClippedLabel>("_descriptionLabel").DrawnText.Should().Be("one\ntwo");
    }

    [TestMethod]
    public void ClippedLabel_RightToLeft_DrawsFromTheRight()
    {
        using var label = new ClippedLabel { Size = new Size(120, 20), BackColor = Color.White, ForeColor = Color.Black, Text = "ab" };

        FirstInk(label).Should().BeLessThan(30);
        label.RightToLeft = RightToLeft.Yes;
        FirstInk(label).Should().BeGreaterThan(80);

        static int FirstInk(Control control)
        {
            using var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, control.ClientRectangle);
            return Enumerable.Range(0, bitmap.Width).First(x =>
                Enumerable.Range(0, bitmap.Height).Any(y => bitmap.GetPixel(x, y).GetBrightness() < 0.5F));
        }
    }

    [TestMethod]
    [DataRow("one\ntwo\nthree\nfour\nfive\nsix", 1, DisplayName = "Short lines")]
    [DataRow("Values were scaled linearly. ", 5000, DisplayName = "Very long")]
    [DataRow("folder\\", 60, DisplayName = "Path with no spaces")]
    [DataRow("👩‍🔬", 200, DisplayName = "Characters that must not be split")]
    public void DescriptionThatDoesNotFit_IsDrawnUpToAnEllipsis(string repeated, int count)
    {
        var description = string.Concat(Enumerable.Repeat(repeated, count)).Trim();
        _panel.Controller.AttachImage(Pictures.Image(30, 20, description));
        Application.DoEvents();

        var drawn = Find<ClippedLabel>("_descriptionLabel").DrawnText;

        drawn.Should().EndWith("…");
        drawn.Length.Should().BeInRange(10, 300);
        description.Should().StartWith(drawn[..^1]);
        StringInfo.ParseCombiningCharacters(description).Should().Contain(drawn.Length - 1);
    }

    [TestMethod]
    [DataRow("_descriptionLabel")]
    [DataRow("_pictureBox")]
    [DataRow("_noPreviewLabel")]
    [DataRow("_openButton")]
    public void Image_ClickedOrOpenedWithTheButton_IsOpened(string name)
    {
        var image = Pictures.Image(30, 20, "Slot 1");
        var opened = new List<ScriptChatImage>();
        _panel.ImageViewer = opened.Add;
        _panel.Controller.AttachImage(image);

        Click(Find<Control>(name));

        opened.Should().Equal(image);
    }

    [TestMethod]
    public void ImageWithNoDescription_CanBeOpenedToo()
    {
        var image = Pictures.Image(30, 20);
        var opened = new List<ScriptChatImage>();
        _panel.ImageViewer = opened.Add;
        _panel.Controller.AttachImage(image);

        Click(Find<Control>("_pictureBox"));
        Find<Button>("_openButton").PerformClick();

        opened.Should().Equal(image, image);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Attached before the session went")]
    [DataRow(true, DisplayName = "Attached after")]
    public void NoSession_DescriptionCanBeReadButTheImageNotRemoved(bool attachAfter)
    {
        var image = Pictures.Image(30, 20, "Slot 1");
        if (!attachAfter) { _panel.Controller.AttachImage(image); }

        _panel.AttachSession(null);
        if (attachAfter) { _panel.Controller.AttachImage(image); }

        AssertReadableButNotRemovable();
        _panel.AttachSession(new ScriptChatSession(_client));
        Find<Button>("_removeButton").Enabled.Should().BeTrue();
    }

    [TestMethod]
    public void TurnInFlight_DescriptionCanBeReadButTheImageNotRemoved()
    {
        var held = new HeldChatClient();
        _panel.AttachSession(new ScriptChatSession(held));
        Find<TextBox>("_inputTextBox").Text = "hello";
        var sending = _panel.SendCurrentInputAsync();

        _panel.Controller.AttachImage(Pictures.Image(30, 20, "Slot 1"));

        AssertReadableButNotRemovable();
        held.Release(FakeChatClient.Text("ok"));
        WaitUntil(() => sending.IsCompleted);
        Find<Button>("_removeButton").Enabled.Should().BeTrue();
    }

    [TestMethod]
    public async Task EditAwaitingADecision_DescriptionCanBeReadButTheImageNotRemoved()
    {
        _panel.AttachSession(new ScriptChatSession(new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new() { ["newScript"] = "var x = 2;", ["summary"] = "Two" }),
            FakeChatClient.Text("Done."))));
        Find<TextBox>("_inputTextBox").Text = "Make it two";
        await _panel.SendCurrentInputAsync();
        _panel.Controller.CanDecide.Should().BeTrue();

        _panel.Controller.AttachImage(Pictures.Image(30, 20, "Slot 1"));

        AssertReadableButNotRemovable();
        _panel.Controller.RejectEdit();
        Find<Button>("_removeButton").Enabled.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("one\ntwo\r\nthree", "one\r\ntwo\r\nthree", DisplayName = "Line breaks")]
    [DataRow("Slot *1* & <b>2</b>", "Slot *1* & <b>2</b>", DisplayName = "Markdown and mnemonics")]
    [DataRow("before\0after", "before\u2400after", DisplayName = "A null, which would end the text")]
    public void ImageForm_ShowsAllOfTheDescriptionAsPlainText(string description, string expected)
    {
        using var form = new AttachedImageForm();

        form.ShowImage(Pictures.Image(30, 20, description));

        FindIn<TextBox>(form, "_descriptionTextBox").Text.Should().Be(expected);
    }

    [TestMethod]
    public void ImageForm_VeryLongDescription_IsKeptWholeAndScrolls()
    {
        var description = string.Concat(Enumerable.Repeat("画像は縮小", 20_000)) + "end";

        using var form = OpenImageForm(Pictures.Image(30, 20, description));

        var box = FindIn<TextBox>(form, "_descriptionTextBox");
        box.Text.Should().Be(description);
        box.ReadOnly.Should().BeTrue();
        box.ScrollBars.Should().Be(ScrollBars.Vertical);
        box.SelectionLength.Should().Be(0);
        box.GetLineFromCharIndex(box.TextLength).Should().BeGreaterThan(100, "it wraps");
    }

    [TestMethod]
    public void ImageForm_ShowsEveryPixelAsItIsSent_FittedToTheWindow()
    {
        // The panel would draw a picture that has a palette in shades of grey.
        using var original = new Bitmap(600, 400, PixelFormat.Format8bppIndexed);
        var palette = original.Palette;
        palette.Entries[0] = Color.FromArgb(200, 30, 90);
        original.Palette = palette;
        using var stream = new MemoryStream();
        original.Save(stream, ImageFormat.Png);

        using var form = OpenImageForm(new ScriptChatImage(stream.ToArray(), "image/png"));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        WaitUntil(() => panel.AnythingToDisplay);

        panel.ImageSize.Should().Be(new Size(600, 400));
        foreach (var corner in new[] { new Point(0, 0), new Point(599, 0), new Point(0, 399), new Point(599, 399) })
        {
            panel.DisplayImage!.GetPixel(corner.X, corner.Y).ToArgb().Should().Be(Color.FromArgb(200, 30, 90).ToArgb());
        }

        AssertFitted(panel);
        FindIn<SplitContainer>(form, "_splitContainer").Panel2Collapsed.Should().BeTrue("it has no description");
    }

    [TestMethod]
    public void ImageForm_WheelZoomsAtOnce_AndTheButtonsResetIt()
    {
        using var form = OpenImageForm(Pictures.Image(600, 400, "Slot 1"));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        WaitUntil(() => panel.AnythingToDisplay);
        var fitted = panel.PaintRect.Width;

        SendMessage(panel.Handle, WmMouseWheel, 120 << 16, 0);
        panel.PaintRect.Width.Should().BeGreaterThan(fitted);

        FindIn<Button>(form, "_actualSizeButton").PerformClick();
        panel.PaintRect.Width.Should().Be(600);

        FindIn<Button>(form, "_fitButton").PerformClick();
        AssertFitted(panel);
        form.ClientSize = new Size(form.ClientSize.Width - 100, form.ClientSize.Height);
        AssertFitted(panel);
    }

    [TestMethod]
    public void ImageForm_TransparentPixels_BecomeWhite()
    {
        using var transparent = new Bitmap(40, 30);
        using var stream = new MemoryStream();
        transparent.Save(stream, ImageFormat.Png);

        using var form = OpenImageForm(new ScriptChatImage(stream.ToArray(), "image/png"));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        WaitUntil(() => panel.AnythingToDisplay);

        Image.IsAlphaPixelFormat(panel.DisplayImage!.PixelFormat).Should().BeFalse();
        panel.DisplayImage.GetPixel(20, 15).ToArgb().Should().Be(Color.White.ToArgb());
    }

    [TestMethod]
    public void ImageForm_UsedBeforeThePictureIsReady_StillFitsIt()
    {
        using var form = OpenImageForm(Pictures.Image(1500, 1000));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        panel.AnythingToDisplay.Should().BeFalse("no messages have been handled since it was opened");

        SendMessage(panel.Handle, WmLeftButtonDown, 1, At(50, 50));
        SendMessage(panel.Handle, WmLeftButtonUp, 0, At(50, 50));
        SendMessage(panel.Handle, WmMouseWheel, 120 << 16, 0);
        WaitUntil(() => panel.AnythingToDisplay);

        AssertFitted(panel);
    }

    [TestMethod]
    [DataRow(WmLeftButtonDown, WmLeftButtonUp, DisplayName = "Left")]
    [DataRow(WmRightButtonDown, WmRightButtonUp, DisplayName = "Right")]
    public void ImageForm_ClickedWithoutDragging_StillFollowsTheWindow(int down, int up)
    {
        using var form = OpenImageForm(Pictures.Image(600, 400));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        WaitUntil(() => panel.AnythingToDisplay);

        SendMessage(panel.Handle, down, 1, At(50, 50));
        SendMessage(panel.Handle, up, 0, At(50, 50));
        form.ClientSize = new Size(form.ClientSize.Width - 100, form.ClientSize.Height);

        AssertFitted(panel);
    }

    [TestMethod]
    public void ImageForm_Dragged_MovesThePictureAndLeavesItThere()
    {
        using var form = OpenImageForm(Pictures.Image(600, 400));
        var panel = FindIn<BitmapDisplayPanel>(form, "_imagePanel");
        WaitUntil(() => panel.AnythingToDisplay);
        var before = panel.PaintRect;

        SendMessage(panel.Handle, WmLeftButtonDown, 1, At(50, 50));
        SendMessage(panel.Handle, WmMouseMove, 1, At(80, 65));
        SendMessage(panel.Handle, WmLeftButtonUp, 0, At(80, 65));

        panel.PaintRect.X.Should().BeApproximately(before.X + 30, 0.01F);
        panel.PaintRect.Y.Should().BeApproximately(before.Y + 15, 0.01F);
        panel.PaintRect.Size.Should().Be(before.Size);
    }

    [TestMethod]
    public void ImageForm_PictureThatCannotBeDrawn_SaysSoAndKeepsTheDescription()
    {
        // Recognised by its first bytes, so it can be attached, but there is no picture in it.
        var damaged = Pictures.Encode(30, 20, ImageFormat.Png)[..40];

        using var form = OpenImageForm(new ScriptChatImage(damaged, "image/png") { Description = "Slot 1" });
        WaitUntil(() => FindIn<Label>(form, "_noPreviewLabel").Visible);

        FindIn<BitmapDisplayPanel>(form, "_imagePanel").Visible.Should().BeFalse();
        FindIn<Button>(form, "_fitButton").Enabled.Should().BeFalse();
        FindIn<Button>(form, "_actualSizeButton").Enabled.Should().BeFalse();
        FindIn<TextBox>(form, "_descriptionTextBox").Text.Should().Be("Slot 1");
    }

    [TestMethod]
    public void ImageForm_ClosedWhileTheImageIsDecoded_DoesNotThrow()
    {
        var form = OpenImageForm(Pictures.Image(3000, 3000));

        form.Dispose();
        for (var i = 0; i < 20; i++)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }

        form.IsDisposed.Should().BeTrue();
    }

    [TestMethod]
    public void ImageWithNoDescription_ShowsNoEmptyLabel()
    {
        _panel.Controller.AttachImage(Pictures.Image(30, 20));

        Find<Label>("_descriptionLabel").Visible.Should().BeFalse();
    }

    [TestMethod]
    public void ConversationWithImages_WhenAttached_NamesThemInTheTranscript()
    {
        var session = new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("ok")));
        session.SendAsync("Look", "var x = 1;", [Pictures.Image(30, 20, "Slot 1"), Pictures.Image(30, 20)], default)
            .GetAwaiter().GetResult();

        _panel.AttachSession(session);

        Transcript.Split("[Image: PNG").Should().HaveCount(3);
        Transcript.Should().Contain("] Slot 1");
    }

    [TestMethod]
    public void RemoveButton_TakesOutItsOwnImageAndDisposesItsPicture()
    {
        var second = Pictures.Image(40, 40);
        _panel.Controller.AttachImage(Pictures.Image(40, 40));
        _panel.Controller.AttachImage(second);
        WaitUntil(() => Views.Count == 2 && Views.All(view => view.Picture is not null));
        var removed = Views[0];
        var picture = removed.Picture!;

        removed.Controls.Find("_removeButton", searchAllChildren: true).OfType<Button>().Single().PerformClick();

        _panel.Controller.Attachments.Should().Equal(second);
        Views.Should().ContainSingle();
        removed.IsDisposed.Should().BeTrue();
        IsDisposed(picture).Should().BeTrue();
        _form.ActiveControl.Should().NotBeNull();
    }

    [TestMethod]
    public void AttachmentsPanel_IsShownOnlyWhileThereAreImages()
    {
        var area = Find<FlowLayoutPanel>("_attachmentsPanel");
        area.Visible.Should().BeFalse();

        var image = Pictures.Image(40, 40);
        _panel.Controller.AttachImage(image);
        area.Visible.Should().BeTrue();
        _panel.Controller.RemoveAttachment(image);

        area.Visible.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(WmPaste, 0, DisplayName = "Right-click menu")]
    [DataRow(WmChar, CtrlV, DisplayName = "Ctrl+V")]
    public void Paste_Bitmap_IsAttachedAsPng(int message, int parameter)
    {
        using var bitmap = Pictures.Bitmap(30, 20);
        SetClipboard(data => data.SetImage(bitmap));

        _ = SendMessage(Find<TextBox>("_inputTextBox").Handle, message, parameter, 0);
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);

        _panel.Controller.Attachments.Single().MediaType.Should().Be("image/png");
        Find<TextBox>("_inputTextBox").Text.Should().BeEmpty();
    }

    [TestMethod]
    public void Paste_BitmapFromAnotherApp_IsAttached()
    {
        using var bitmap = Pictures.Bitmap(30, 20);
        var data = new OtherAppsBitmap();
        data.SetImage(bitmap);
        _panel.ClipboardReader = () => data;

        Paste().Should().BeTrue();
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);
    }

    [TestMethod]
    public void Paste_BitmapTheHostIsStillShowing_LeavesItUsable()
    {
        // A data object from this same app gives back the very bitmap that was put into it.
        using var bitmap = Pictures.Bitmap(30, 20);
        SetClipboard(data => data.SetData(DataFormats.Bitmap, bitmap));

        Paste();
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);

        IsDisposed(bitmap).Should().BeFalse();
        Paste();
        WaitUntil(() => _panel.Controller.Attachments.Count == 2);
    }

    [TestMethod]
    public void ChosenFile_StillBeingRead_HasAlreadyMovedFocusToTheInput()
    {
        var path = AddFile("part.png", Pictures.Encode(300, 200, ImageFormat.Png));
        _panel.FilePicker = () => [path];
        Find<Button>("_attachButton").Focus();

        Find<Button>("_attachButton").PerformClick();

        _panel.ActiveControl.Should().BeSameAs(Find<TextBox>("_inputTextBox"));
        Find<Button>("_attachButton").Focus();
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);
        _panel.ActiveControl.Should().BeSameAs(Find<Button>("_attachButton"), "focus is not taken once the read ends");
    }

    [TestMethod]
    public void Paste_FileWithItsNameAsText_AttachesTheFile()
    {
        var path = AddFile("part.jpg", Pictures.Encode(30, 20, ImageFormat.Jpeg));
        SetClipboard(data =>
        {
            data.SetData(DataFormats.FileDrop, new[] { path });
            data.SetText("part.jpg");
        });

        Paste().Should().BeTrue();
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);

        _panel.Controller.Attachments.Single().MediaType.Should().Be("image/jpeg");
    }

    [TestMethod]
    public void Paste_TextWithAPictureOfIt_IsLeftToTheTextBox()
    {
        using var bitmap = Pictures.Bitmap(30, 20);
        SetClipboard(data =>
        {
            data.SetText("cells from a spreadsheet");
            data.SetImage(bitmap);
        });

        Paste().Should().BeFalse();

        _panel.Controller.Attachments.Should().BeEmpty();
    }

    [TestMethod]
    public void Paste_ClipboardLocked_IsLeftToTheTextBox()
    {
        _panel.ClipboardReader = () => throw new ExternalException("locked by another app");

        Paste().Should().BeFalse();

        Status.Should().NotContain("image");
    }

    [TestMethod]
    public async Task Paste_ThenEnterStraightAway_DoesNotSendWithoutTheImage()
    {
        using var bitmap = Pictures.Bitmap(2000, 2000);
        SetClipboard(data => data.SetImage(bitmap));
        Find<TextBox>("_inputTextBox").Text = "What is this?";

        Paste();
        await _panel.SendCurrentInputAsync();

        _client.ReceivedRequests.Should().BeEmpty();
        WaitUntil(() => _panel.Controller.Attachments.Count == 1);
        Find<TextBox>("_inputTextBox").Text.Should().Be("What is this?");
    }

    [TestMethod]
    public void Paste_FilesOfWhichOneIsAnImage_AttachesItAndSaysWhyNotTheOthers()
    {
        var paths = new[]
        {
            AddFile("part.png", Pictures.Encode(30, 20, ImageFormat.Png)),
            AddFile("notes.txt", [.. "hello there"u8]),
            _folder.FullName,
        };
        SetClipboard(data => data.SetData(DataFormats.FileDrop, paths));

        Paste();
        WaitUntil(() => Status.StartsWith("Not attached: 2 of 3.", StringComparison.Ordinal));

        Status.Should().Contain("PNG, JPEG, GIF and WebP");
        _panel.Controller.Attachments.Should().ContainSingle();
    }

    [TestMethod]
    public void FilePicker_Fails_SaysSoOnTheStatusLine()
    {
        _panel.FilePicker = () => throw new InvalidOperationException("no dialogue here");

        Find<Button>("_attachButton").PerformClick();

        WaitUntil(() => Status.Contains("no dialogue here", StringComparison.Ordinal));
    }

    [TestMethod]
    public void HostImageButton_IsShownOnlyWhenTheHostOffersImages()
    {
        var button = Find<Button>("_attachHostImageButton");
        button.Visible.Should().BeFalse();

        _panel.HostImageProvider = () => null;
        button.Visible.Should().BeTrue();
        button.PerformClick();
        Status.Should().Contain("no image");

        _panel.HostImageProvider = null;
        button.Visible.Should().BeFalse();
    }

    [TestMethod]
    public void HostPanel_HostImageProvider_ReachesTheInnerPanel()
    {
        using var host = new ScriptChatHostPanel();
        Func<ScriptChatImage?> provider = () => null;

        host.HostImageProvider = provider;

        host.HostImageProvider.Should().BeSameAs(provider);
        host.Controls.Find("_chatPanel", searchAllChildren: true).OfType<ScriptChatPanel>().Single()
            .HostImageProvider.Should().BeSameAs(provider);
    }

    [TestMethod]
    public void AttachButtons_WhileATurnIsInFlight_AreDisabled()
    {
        var held = new HeldChatClient();
        _panel.AttachSession(new ScriptChatSession(held));
        _panel.HostImageProvider = () => null;
        Find<TextBox>("_inputTextBox").Text = "hello";

        var sending = _panel.SendCurrentInputAsync();

        Find<Button>("_attachButton").Enabled.Should().BeFalse();
        Find<Button>("_attachHostImageButton").Enabled.Should().BeFalse();
        held.Release(FakeChatClient.Text("ok"));
        WaitUntil(() => sending.IsCompleted);
        Find<Button>("_attachButton").Enabled.Should().BeTrue();
    }

    [TestMethod]
    public void AttachButtons_ToolTips_SayThatAnImageIsSentAgain()
    {
        var toolTip = (ToolTip)typeof(ScriptChatPanel)
            .GetField("_toolTip", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;

        foreach (var name in new[] { "_attachButton", "_attachHostImageButton" })
        {
            toolTip.GetToolTip(Find<Button>(name)).Should().Contain("again with every later one");
        }
    }

    [TestMethod]
    [DynamicData(nameof(UndrawableImages))]
    public void ImageThatCannotBeDrawn_SaysSoAndIsStillAttached(string name, ScriptChatImage image)
    {
        _panel.Controller.AttachImage(image).Should().BeTrue(name);

        WaitUntil(() => Views.Single().Controls.Find("_noPreviewLabel", searchAllChildren: true).Single().Visible);

        Views.Single().Picture.Should().BeNull();
    }

    public static IEnumerable<object[]> UndrawableImages()
    {
        yield return ["nothing after the header", TestImages.PngImage()];

        // Only the header says that it is huge.
        var huge = Pictures.Encode(30, 20, ImageFormat.Png);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(16), 30_000);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(20), 30_000);
        yield return ["too many pixels", new ScriptChatImage(huge, "image/png")];

        var webP = Convert.FromBase64String("UklGRiIAAABXRUJQVlA4IBYAAAAwAQCdASoBAAEADsD+JaQAA3AAAAAA");
        yield return ["WebP", new ScriptChatImage(webP, "image/webp")];
    }

    [TestMethod]
    public void LargeImage_IsKeptSmallInMemoryAndInShape()
    {
        _panel.Controller.AttachImage(Pictures.Image(3000, 1500));

        WaitUntil(() => Views.Single().Picture is not null);

        var picture = Views.Single().Picture!;
        picture.Width.Should().BeLessThan(600);
        picture.Width.Should().Be(picture.Height * 2);
    }

    [TestMethod]
    public void Panel_DisposedWhileAnImageIsDecoded_DoesNotThrow()
    {
        _panel.Controller.AttachImage(Pictures.Image(3000, 3000));
        var view = Views.Single();

        _form.Dispose();
        for (var i = 0; i < 20; i++)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }

        view.IsDisposed.Should().BeTrue();
        view.Picture.Should().BeNull();
    }

    [TestMethod]
    [DataRow(9F, 280)]
    [DataRow(9F, 420)]
    [DataRow(13.5F, 420)]
    [DataRow(13.5F, 640)]
    [DataRow(18F, 560)]
    [DataRow(18F, 840)]
    public void Images_AtAnyScale_FitAcrossThePanel(float fontSize, int width)
    {
        using var font = new Font("Segoe UI", fontSize);
        _form.Font = font;

        // The panel and not the form, which Windows keeps no larger than the screen.
        _panel.Dock = DockStyle.None;
        _panel.Size = new Size(width, (int)(560 * fontSize / 9));
        _panel.HostImageProvider = () => null;
        for (var i = 0; i < 6; i++)
        {
            _panel.Controller.AttachImage(Pictures.Image(400, 300, i % 2 == 0
                ? "Original 4096 x 3000, 16-bit mono (CV_16UC1), shown here at quarter size and stretched to 8-bit."
                : null));
        }

        Application.DoEvents();

        var area = Find<FlowLayoutPanel>("_attachmentsPanel");
        area.HorizontalScroll.Visible.Should().BeFalse();
        area.Height.Should().BeLessThanOrEqualTo((int)(150 * _panel.CurrentAutoScaleDimensions.Height / 15) + 2);
        foreach (var view in Views)
        {
            view.Left.Should().BeGreaterThanOrEqualTo(0);
            view.Right.Should().BeLessThanOrEqualTo(area.ClientSize.Width);
            AssertHoldsItsChildren(view);
        }

        foreach (var name in new[] { "_attachButton", "_attachHostImageButton" })
        {
            var button = Find<Button>(name);
            button.Parent!.ClientRectangle.Contains(button.Bounds).Should().BeTrue($"{name} is {button.Bounds} in {button.Parent.ClientRectangle}");
            button.Width.Should().BeGreaterThanOrEqualTo(button.PreferredSize.Width);
        }

        Find<TextBox>("_inputTextBox").Height.Should().BeGreaterThan((int)(40 * fontSize / 9));
        Find<MarkdownTextBox>("_transcriptTextBox").Height.Should().BeGreaterThan((int)(120 * fontSize / 9));
    }

    private void AssertReadableButNotRemovable()
    {
        var opened = new List<ScriptChatImage>();
        _panel.ImageViewer = opened.Add;

        Find<Button>("_removeButton").Enabled.Should().BeFalse();
        Find<Label>("_descriptionLabel").Enabled.Should().BeTrue();
        Find<Button>("_openButton").PerformClick();

        opened.Should().ContainSingle().Which.Description.Should().Be("Slot 1");
    }

    private static void Click(Control control) =>
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, [EventArgs.Empty]);

    private static AttachedImageForm OpenImageForm(ScriptChatImage image)
    {
        var form = new AttachedImageForm { StartPosition = FormStartPosition.Manual, Location = new Point(-20_000, -20_000) };
        form.ShowImage(image);
        form.Show();
        return form;
    }

    private static nint At(int x, int y) => (y << 16) | x;

    private static void AssertFitted(BitmapDisplayPanel panel)
    {
        var fit = Math.Min((float)panel.ClientSize.Width / panel.ImageSize.Width, (float)panel.ClientSize.Height / panel.ImageSize.Height);
        panel.PaintRect.Width.Should().BeApproximately(panel.ImageSize.Width * fit, 1);
        panel.PaintRect.Height.Should().BeApproximately(panel.ImageSize.Height * fit, 1);
    }

    private static void AssertHoldsItsChildren(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Visible)
            {
                parent.ClientRectangle.Contains(child.Bounds).Should().BeTrue($"{child.Name} is {child.Bounds} in {parent.Name} {parent.ClientRectangle}");
                AssertHoldsItsChildren(child);
            }
        }
    }

    private List<AttachedImageView> Views =>
        [.. Find<FlowLayoutPanel>("_attachmentsPanel").Controls.OfType<AttachedImageView>()];

    private string Status => Find<Label>("_statusLabel").Text;

    private string Transcript => Find<MarkdownTextBox>("_transcriptTextBox").Text;

    private T Find<T>(string name)
        where T : Control =>
        FindIn<T>(_panel, name);

    private static T FindIn<T>(Control parent, string name)
        where T : Control =>
        parent.Controls.Find(name, searchAllChildren: true).OfType<T>().First();

    private string AddFile(string name, byte[] contents)
    {
        var path = Path.Combine(_folder.FullName, name);
        File.WriteAllBytes(path, contents);
        return path;
    }

    private void SetClipboard(Action<DataObject> fill)
    {
        var data = new DataObject();
        fill(data);
        _panel.ClipboardReader = () => data;
    }

    /// <summary>
    /// Pastes without going through the text box, which would paste the user's real clipboard
    /// whenever the panel leaves it to.
    /// </summary>
    /// <returns>Whether the panel took it.</returns>
    private bool Paste()
    {
        var e = new CancelEventArgs();
        _panel.OnInputPasting(_panel, e);
        return e.Cancel;
    }

    /// <summary>
    /// Behaves as the real clipboard does with a bitmap from another app: it says that there is one,
    /// but only the typed methods give it.
    /// </summary>
    private sealed class OtherAppsBitmap : DataObject
    {
        [Obsolete("Matches the method it overrides.")]
        public override object? GetData(string format, bool autoConvert) =>
            format == DataFormats.Bitmap ? null : base.GetData(format, autoConvert);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > TimeSpan.FromSeconds(10)) { throw new TimeoutException("It never happened."); }

            Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    private static bool IsDisposed(Image image)
    {
        try
        {
            _ = image.Width;
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
