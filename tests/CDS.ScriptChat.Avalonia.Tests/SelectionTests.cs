using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;

using AwesomeAssertions;

using CDS.ScriptChat.Core.Tests;

using MarkView.Avalonia;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Selecting and copying from replies, wide tables and diffs.</summary>
[TestClass]
public sealed class SelectionTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Dragging_AcrossProseAndCode_SelectsAndCopiesBoth(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = await ShowReplyAsync(SampleReplies.Code);
        var viewer = Reply(harness);

        harness.Window.Drag(
            harness.Window.PointOfText(viewer, "Your blur"),
            harness.Window.PointOfText(viewer, "foreach"));
        harness.Window.Press(PhysicalKey.C, Ui.CommandKey);
        await Ui.WaitUntilAsync(() => harness.Window.Clipboard is not null);

        var copied = await harness.Window.Clipboard!.TryGetTextAsync();
        copied.Should().StartWith("Your blur").And.Contain("List<int> written");

        // Wrapped on screen, but one line in the script it is pasted into.
        copied.Should().Contain("maxValue: 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.BinaryInv, blockSize: 31, c: 7);");
    });

    [TestMethod]
    public Task CodeCopyButton_Clicked_CopiesExactlyTheCode() => Ui.RunAsync(async () =>
    {
        using var harness = await ShowReplyAsync(SampleReplies.Code);

        harness.Window.Click(Reply(harness).All<Button>().First(b => b.Classes.Contains("markdown-code-copy")));

        var copied = (await harness.Window.Clipboard!.TryGetTextAsync())!;
        copied.Should().StartWith("using var grey");
        copied.TrimEnd().Should().EndWith("}");
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task WideTable_Always_ScrollsSidewaysAndCanStillBeSelected(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = await ShowReplyAsync(SampleReplies.Table);
        var viewer = Reply(harness);
        var grid = viewer.All<Grid>().Last(g => g.Classes.Contains("markdown-table"));
        var bar = grid.GetVisualParent()!.GetVisualChildren().OfType<ScrollBar>().Single();
        bar.IsVisible.Should().BeTrue();

        harness.Window.MouseWheel(harness.Window.PointIn(grid, 40, 40), new Vector(-2, 0));
        Ui.Settle();
        bar.Value.Should().BePositive();

        bar.Value = bar.Maximum;
        Ui.Settle();
        harness.Window.Drag(
            harness.Window.PointOfText(viewer, "Backlit"),
            harness.Window.PointOfText(viewer, "Documentation"));
        viewer.SelectedText.Should().StartWith("Backlit parts").And.Contain("AdaptiveThreshold");

        viewer.SelectAll();
        viewer.SelectedText.Should().Contain("Threshold\t0.4 ms\tUniform only");
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Dragging_AcrossDiffLines_SelectsAndCopiesThem(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());
        await harness.AskAsync("Set x to 2");
        var diff = harness.Panel.All<DiffView>().Single();

        harness.Window.Drag(
            harness.Window.PointOfText(diff, "var x = 1;"),
            harness.Window.PointOfText(diff, "var y = 1;"));
        harness.Window.Press(PhysicalKey.C, Ui.CommandKey);

        (await harness.Window.Clipboard!.TryGetTextAsync()).Should().Be("var x = 1;\n+ var x = 2;\n  ");
    });

    [TestMethod]
    public Task WideDiff_Always_ScrollsSideways() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit("var x = " + new string('1', 200) + ";"));
        await harness.AskAsync("Make it long");
        var diff = harness.Panel.All<DiffView>().Single();
        var bar = diff.All<ScrollBar>().Single(b => b.IsVisible);

        harness.Window.MouseWheel(harness.Window.PointIn(diff, 40, 15), new Vector(-2, 0));
        Ui.Settle();

        bar.Value.Should().BePositive();
    });

    private static async Task<PanelHarness> ShowReplyAsync(string markdown)
    {
        var harness = PanelHarness.With(FakeChatClient.Text(markdown));
        harness.Window.Height = 1400;
        await harness.AskAsync("hello");
        return harness;
    }

    private static MarkdownViewer Reply(PanelHarness harness) => harness.Panel.All<MarkdownViewer>().Last();
}
