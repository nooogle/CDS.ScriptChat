using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

using AwesomeAssertions;

using CDS.ScriptChat.Core.Tests;

using MarkView.Avalonia;
using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// A reply can load nothing, whatever it contains and whatever the host has set for its own
/// viewers (D17, D32). These must pass before MarkView is upgraded.
/// </summary>
[TestClass]
public sealed class ReplyPrivacyTests
{
    private string _file = "";

    [TestInitialize]
    public void CreateLocalImage()
    {
        _file = Path.Combine(Path.GetTempPath(), $"cds-scriptchat-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(_file, HostileReply.Png);
    }

    [TestCleanup]
    public void DeleteLocalImage() => File.Delete(_file);

    /// <summary>The control: if this fetched nothing, the test below would prove nothing.</summary>
    [TestMethod]
    public Task DefaultViewer_WithAHostileReply_DoesMakeRequestsAndDrawImages() => Ui.RunAsync(async () =>
    {
        using var server = new Canary();
        using var network = new NetworkEvents();
        MarkdownViewerDefaults.ClearImageCache();

        var viewer = new MarkdownViewer { Markdown = HostileReply.Build(server.Origin, _file) };
        var window = Ui.Show(viewer, height: 1200);
        await Ui.WaitUntilAsync(() => !server.Requests.IsEmpty && network.Count > 0 && ImagesDrawn(viewer) > 0);

        window.Close();
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Panel_WithAHostileReply_LoadsNothing(bool hostUndoesTheSettings) => Ui.RunAsync(async () =>
    {
        using var server = new Canary();
        using var network = new NetworkEvents();
        MarkdownViewerDefaults.ClearImageCache();
        var host = new HostExtension();
        if (hostUndoesTheSettings)
        {
            MarkdownViewerDefaults.UrlTransform = (url, _) => url;
            MarkdownViewerDefaults.Extensions.Add(host);
        }

        using var harness = PanelHarness.With(FakeChatClient.Text(HostileReply.Build(server.Origin, _file)));
        var links = new List<string>();
        harness.Panel.LinkLauncher = links.Add;
        harness.Window.Height = 1400;
        network.Reset();

        await harness.AskAsync("hello");
        await Task.Delay(500);
        HoverAndTabThrough(harness);
        await Task.Delay(200);
        Ui.Settle();

        host.Registered.Should().Be(hostUndoesTheSettings);
        server.Requests.Should().BeEmpty();
        network.Count.Should().Be(0);
        ImagesDrawn(harness.Panel).Should().Be(0);
        links.Should().BeEmpty();

        // The control for the empty list above: the server really was still there to be asked.
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        using var reply = await client.GetAsync(server.Origin + "/still-listening");
        server.Requests.Should().Equal("/still-listening");
    });

    [TestMethod]
    public Task Link_ToTheWeb_OpensOnceAndOnlyWhenClicked() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text("See the [web](https://example.com/ok) page."));
        var links = new List<string>();
        harness.Panel.LinkLauncher = links.Add;
        await harness.AskAsync("hello");

        var point = harness.Window.PointOfText(harness.Entries[1], "web");
        harness.Window.MouseMove(point);
        Ui.Settle();
        links.Should().BeEmpty();

        harness.Window.Click(point);
        links.Should().Equal("https://example.com/ok");
    });

    [TestMethod]
    [DataRow("javascript:alert(1)")]
    [DataRow("file:///C:/Windows/System32/calc.exe")]
    [DataRow("ms-settings:about")]
    [DataRow(@"\\\\server\share\a.exe")]
    [DataRow("calc.exe")]
    [DataRow("mailto:a@example.com")]
    public Task Link_ToAnythingElse_DoesNothing(string url) => Ui.RunAsync(async () =>
    {
        MarkdownViewerDefaults.UrlTransform = (link, _) => link;
        using var harness = PanelHarness.With(FakeChatClient.Text($"[target]({url})"));
        var links = new List<string>();
        harness.Panel.LinkLauncher = links.Add;
        await harness.AskAsync("hello");

        harness.Window.Click(harness.Window.PointOfText(harness.Entries[1], "target"));

        links.Should().BeEmpty();
    });

    [TestMethod]
    public Task Link_ThatCannotBeOpened_IsLoggedWithoutItsAddress() => Ui.RunAsync(async () =>
    {
        using var log = new CapturingLoggerProvider();
        using var harness = PanelHarness.With(FakeChatClient.Text("[web](https://example.com/zebra)"));
        harness.Panel.LoggerFactory = log;
        harness.Panel.LinkLauncher = url => throw new InvalidOperationException($"No handler for {url}");
        await harness.AskAsync("hello");

        harness.Window.Click(harness.Window.PointOfText(harness.Entries[1], "web"));

        var entry = log.Entries.Single(e => e.EventId.Id == 2300);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Exception.Should().BeNull();
        entry.Message.Should().Contain("InvalidOperationException");
        log.Entries.Should().NotContain(e => e.Message.Contains("zebra") || $"{e.Exception}".Contains("zebra"));
    });

    [TestMethod]
    public Task RawHtml_InAReply_IsShownAsText() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text("Use a List<int> here."));

        await harness.AskAsync("hello");

        harness.Panel.Shows("List<int>").Should().BeTrue();
    });

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public Task Conversation_BeingShown_IsNotWrittenToDisk() => Ui.RunAsync(async () =>
    {
        // Far more than a test runner writes about itself, so that a copy could not be missed.
        var reply = string.Concat(Enumerable.Repeat("Some words of a reply.\n\n", 10_000));
        using var harness = PanelHarness.With(FakeChatClient.Text(reply));
        var before = ProcessWrites.Bytes;

        await harness.AskAsync("hello");
        (ProcessWrites.Bytes - before).Should().BeLessThan((ulong)reply.Length / 2);

        // The control: the counter does see such a write.
        before = ProcessWrites.Bytes;
        await File.WriteAllTextAsync(_file, reply);
        (ProcessWrites.Bytes - before).Should().BeGreaterThanOrEqualTo((ulong)reply.Length);
    });

    private static void HoverAndTabThrough(PanelHarness harness)
    {
        for (var y = 5; y < 1200; y += 12)
        {
            for (var x = 15; x < 400; x += 40) { harness.Window.MouseMove(new Point(x, y)); }
        }

        for (var i = 0; i < 20; i++) { harness.Window.Press(PhysicalKey.Tab); }
    }

    private static int ImagesDrawn(Visual root) => root.All<Image>().Count(i => i.Source is not null);

    /// <summary>A host's own extension that undoes the privacy settings of every viewer in the app.</summary>
    private sealed class HostExtension : IMarkViewExtension
    {
        public bool Registered { get; private set; }

        public void Register(AvaloniaRenderer renderer)
        {
            Registered = true;
            renderer.UrlTransform = (url, _) => url;
            renderer.ResourceResolver = null;
        }
    }
}
