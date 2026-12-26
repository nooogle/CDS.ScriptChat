using Avalonia.Headless;
using Avalonia.Input;

using AwesomeAssertions;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// Up and Down walk through this conversation's prompts, but only when the caret has nowhere
/// further to go. Which prompts come back is Core's, and tested there.
/// </summary>
[TestClass]
public sealed class PromptRecallTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task UpAndDown_FromADraft_WalkBackAndReturnToIt(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.WithReplies(2);
        await harness.AskAsync("first");
        await harness.AskAsync("second");
        harness.Window.KeyTextInput("draft");

        Press(harness, PhysicalKey.ArrowUp).Should().Be("second");
        harness.Input.CaretIndex.Should().Be("second".Length);
        Press(harness, PhysicalKey.ArrowUp).Should().Be("first");
        Press(harness, PhysicalKey.ArrowUp).Should().Be("first");
        Press(harness, PhysicalKey.ArrowDown).Should().Be("second");
        Press(harness, PhysicalKey.ArrowDown).Should().Be("draft");
    });

    [TestMethod]
    public Task Up_FromTheSecondOfTwoLines_MovesTheCaretFirst() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("first");
        harness.Input.Text = "one\ntwo";
        harness.Input.CaretIndex = 7;
        Ui.Settle();

        Press(harness, PhysicalKey.ArrowUp).Should().Be("one\ntwo");
        Press(harness, PhysicalKey.ArrowUp).Should().Be("first");
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Up_FromTheEndOfAWrappedLine_MovesThroughEveryLineFirst(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("first");
        var wrapped = string.Concat(Enumerable.Repeat("words that wrap ", 12));
        harness.Window.KeyTextInput(wrapped);
        Ui.Settle();

        Press(harness, PhysicalKey.ArrowUp).Should().Be(wrapped);

        var presses = 1;
        while (Press(harness, PhysicalKey.ArrowUp) == wrapped) { (++presses).Should().BeLessThan(20); }

        // At least once for each of the lines it wraps to.
        presses.Should().BeGreaterThanOrEqualTo(3);
        harness.Input.Text.Should().Be("first");
    });

    [TestMethod]
    public Task Up_FromTheMiddleOfAWrappedPrompt_VisitsEachLineOnceThenRecalls() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("first");
        var wrapped = string.Concat(Enumerable.Repeat("words that wrap ", 12));
        harness.Window.KeyTextInput(wrapped);
        harness.Input.CaretIndex = 155;
        Ui.Settle();

        // Three lines above it, away from any wrap.
        for (var i = 0; i < 3; i++) { Press(harness, PhysicalKey.ArrowUp).Should().Be(wrapped); }

        Press(harness, PhysicalKey.ArrowUp).Should().Be("first");
    });

    [TestMethod]
    public Task UpAndDown_FromTheMiddleOfTheOnlyLine_RecallAtOnce() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("first");
        harness.Window.KeyTextInput("draft");
        harness.Input.CaretIndex = 2;

        Press(harness, PhysicalKey.ArrowUp).Should().Be("first");
        harness.Input.CaretIndex = 2;
        Press(harness, PhysicalKey.ArrowDown).Should().Be("draft");
    });

    [TestMethod]
    [DataRow(RawInputModifiers.Shift)]
    [DataRow(RawInputModifiers.Control)]
    public Task Up_WithAModifier_IsLeftToTheTextBox(RawInputModifiers modifiers) => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("first");

        harness.Window.Press(PhysicalKey.ArrowUp, modifiers);

        harness.Input.Text.Should().BeNullOrEmpty();
    });

    [TestMethod]
    public Task TypingAfterARecall_KeepsTheBindingAndSendsTheEditedText() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(2);
        await harness.AskAsync("first");
        Press(harness, PhysicalKey.ArrowUp);

        await harness.AskAsync(", again");

        harness.Session.Turns[^2].Text.Should().Be("first, again");
    });

    private static string? Press(PanelHarness harness, PhysicalKey key)
    {
        harness.Window.Press(key);
        return harness.Input.Text;
    }
}
