using System.Collections.Specialized;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

using AwesomeAssertions;

using CDS.ScriptChat.Core.Tests;

using MarkView.Avalonia;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>The transcript follows new replies, but never takes the user away from what they are reading.</summary>
[TestClass]
public sealed class ScrollingTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task NewReply_WhenAtTheEnd_IsFollowed(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall), FakeChatClient.Text(SampleReplies.Tall));

        await harness.AskAsync("one");
        harness.Scroller.Offset.Y.Should().BePositive();
        harness.DistanceFromEnd.Should().BeLessThan(2);

        await harness.AskAsync("two");
        harness.DistanceFromEnd.Should().BeLessThan(2);
    });

    [TestMethod]
    public Task NewReply_WhenTheUserHasScrolledUp_DoesNotMoveThem() => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        using var harness = PanelHarness.With(new SecondReplyHeldClient(FakeChatClient.Text(SampleReplies.Tall), held));
        await harness.AskAsync("one");
        harness.Input.Focus();
        harness.Window.KeyTextInput("two");
        harness.Window.Press(PhysicalKey.Enter);

        WheelOverTranscript(harness, 6);
        var reading = harness.Scroller.Offset.Y;
        harness.DistanceFromEnd.Should().BeGreaterThan(100);
        held.Release(FakeChatClient.Text(SampleReplies.Tall));
        await Ui.WaitUntilAsync(() => harness.Entries.Count == 4);

        harness.Scroller.Offset.Y.Should().Be(reading);
    });

    [TestMethod]
    public Task ScrollingUp_JustAsAReplyArrives_IsNotUndone() => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        using var harness = PanelHarness.With(new SecondReplyHeldClient(FakeChatClient.Text(SampleReplies.Tall), held));
        await harness.AskAsync("one");
        harness.Input.Focus();
        harness.Window.KeyTextInput("two");
        harness.Window.Press(PhysicalKey.Enter);
        harness.DistanceFromEnd.Should().BeLessThan(2);
        var end = harness.Scroller.Offset.Y;

        // Both before the next layout pass, so that they are reported as one change. The headless
        // wheel runs a pass of its own, so the offset is set the way the wheel would set it.
        var changes = new List<ScrollChangedEventArgs>();
        harness.Scroller.ScrollChanged += (_, e) => changes.Add(e);
        ((INotifyCollectionChanged)harness.Panel.Controller.Transcript).CollectionChanged +=
            (_, _) => harness.Scroller.Offset -= new Vector(0, 150);
        held.Release(FakeChatClient.Text(SampleReplies.Tall));
        await Ui.WaitUntilAsync(() => harness.Entries.Count == 4);
        changes.Should().Contain(e => e.OffsetDelta.Y < 0 && e.ExtentDelta.Y > 0);

        harness.Scroller.Offset.Y.Should().BeLessThan(end);
    });

    [TestMethod]
    public Task Sending_WhenTheUserHasScrolledUp_ShowsTheirPrompt() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall), FakeChatClient.Text("ok"));
        await harness.AskAsync("one");
        WheelOverTranscript(harness, 6);
        harness.DistanceFromEnd.Should().BeGreaterThan(100);

        await harness.AskAsync("two");

        harness.DistanceFromEnd.Should().BeLessThan(2);
    });

    [TestMethod]
    public Task ScrollingBackToTheEnd_Always_StartsFollowingAgain() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall));
        await harness.AskAsync("one");
        WheelOverTranscript(harness, 6);
        WheelOverTranscript(harness, -40);

        harness.Window.Height = 500;
        Ui.Settle();

        harness.DistanceFromEnd.Should().BeLessThan(2);
    });

    [TestMethod]
    public Task SwitchingTabsAway_WhenAtTheEnd_KeepsFollowing() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall), FakeChatClient.Text(SampleReplies.Tall));
        await harness.AskAsync("one");

        harness.Window.Content = null;
        Ui.Settle();
        harness.Window.Content = harness.Panel;
        Ui.Settle();
        harness.Window.Width = 300;
        Ui.Settle();
        harness.Window.Width = 600;
        Ui.Settle();

        harness.DistanceFromEnd.Should().BeLessThan(2);
    });

    [TestMethod]
    public Task Deciding_WhenTheUserHasScrolledUp_DoesNotMoveThem() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit(text: SampleReplies.Tall));
        await harness.AskAsync("one");
        WheelOverTranscript(harness, 6);
        var reading = harness.Scroller.Offset.Y;

        harness.Window.Click(harness.Accept);

        harness.Scroller.Offset.Y.Should().BeApproximately(reading, 1);
    });

    [TestMethod]
    public Task ClickingInATallReply_Always_LeavesTheTranscriptWhereItIs() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text(SampleReplies.Tall));
        await harness.AskAsync("one");
        WheelOverTranscript(harness, 10);
        var reading = harness.Scroller.Offset.Y;

        harness.Window.Click(harness.Window.PointIn(harness.Scroller, 100, 200));

        harness.Scroller.Offset.Y.Should().Be(reading);
    });

    [TestMethod]
    [DataRow("prose")]
    [DataRow("code")]
    [DataRow("diff")]
    [DataRow("table")]
    public Task Wheel_OverAnyPartOfAReply_ScrollsTheTranscript(string part) => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(
            [FakeChatClient.Text(SampleReplies.Code), FakeChatClient.Text(SampleReplies.Table), .. PanelHarness.ProposeEdit()]);
        await harness.AskAsync("one");
        await harness.AskAsync("two");
        await harness.AskAsync("three");
        harness.Window.Height = 400;
        Ui.Settle();
        Visual target = part switch
        {
            "prose" => harness.Panel.All<MarkdownViewer>().ElementAt(3),
            "code" => harness.Panel.All<Border>().First(b => b.Classes.Contains("markdown-code-block")),
            "diff" => harness.Panel.All<DiffView>().Single(),
            _ => harness.Panel.All<Grid>().Last(g => g.Classes.Contains("markdown-table")),
        };
        harness.Scroller.Offset += new Vector(0, target.TranslatePoint(default, harness.Scroller)!.Value.Y - 100);
        Ui.Settle();

        // Slanted, as a real trackpad swipe is.
        var before = harness.Scroller.Offset.Y;
        harness.Window.MouseWheel(harness.Window.PointIn(target, 30, 10), new Vector(-0.1, 1));
        Ui.Settle();

        harness.Scroller.Offset.Y.Should().BeLessThan(before);
    });

    private static void WheelOverTranscript(PanelHarness harness, int steps)
    {
        for (var i = 0; i < Math.Abs(steps); i++)
        {
            harness.Window.MouseWheel(harness.Window.PointIn(harness.Scroller, 50, 100), new Vector(0, Math.Sign(steps)));
            Ui.Settle();
        }
    }

    /// <summary>Answers the first turn at once and leaves the second in flight.</summary>
    private sealed class SecondReplyHeldClient(ChatResponse first, HeldChatClient held) : IChatClient
    {
        private bool _answered;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (_answered)
            {
                return held.GetResponseAsync(messages, options, cancellationToken);
            }

            _answered = true;
            return Task.FromResult(first);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
