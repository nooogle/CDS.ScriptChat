using Avalonia.Headless;
using Avalonia.Input;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using MarkView.Avalonia;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Sending a turn, and what the panel does while it is in flight and when it fails.</summary>
[TestClass]
public sealed class SendTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Enter_WithAPrompt_ShowsPromptAndReply(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text("Use **Canny**."));

        await harness.AskAsync("How do I find edges?");

        harness.Entries.Should().HaveCount(2);
        harness.Entries[0].Shows("How do I find edges?").Should().BeTrue();
        harness.Entries[1].Shows("Canny").Should().BeTrue();
        harness.Input.Text.Should().BeNullOrEmpty();
        harness.Status.Should().Be("Ready.");
    });

    [TestMethod]
    public Task SendButton_Clicked_SendsAndReturnsFocusToTheInputBox() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Input.Focus();
        harness.Window.KeyTextInput("hello");

        harness.Window.Click(harness.Send);
        await Ui.WaitUntilAsync(() => !harness.Panel.Controller.IsSending);

        harness.Entries.Should().HaveCount(2);
        harness.Input.IsFocused.Should().BeTrue();
    });

    [TestMethod]
    [DataRow(RawInputModifiers.Shift)]
    [DataRow(RawInputModifiers.Control)]
    public Task Enter_WithAModifier_AddsANewlineInstead(RawInputModifiers modifiers) => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Input.Focus();
        harness.Window.KeyTextInput("one");
        harness.Window.Press(PhysicalKey.Enter, modifiers);
        harness.Window.KeyTextInput("two");
        Ui.Settle();

        harness.Input.Text!.ReplaceLineEndings("\n").Should().Be("one\ntwo");
        harness.Entries.Should().BeEmpty();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Enter_WithABlankPrompt_SendsNothingAndAddsNoNewline() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        harness.Input.Focus();
        harness.Window.KeyTextInput("  ");
        harness.Window.Press(PhysicalKey.Enter);

        harness.Entries.Should().BeEmpty();
        harness.Input.Text.Should().Be("  ");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task TurnInFlight_Always_DisablesInputAndSaysSo() => Ui.RunAsync(async () =>
    {
        var client = new HeldChatClient();
        using var harness = PanelHarness.With(client);
        harness.Input.Focus();
        harness.Window.KeyTextInput("hello");
        harness.Window.Press(PhysicalKey.Enter);

        harness.Input.IsEffectivelyEnabled.Should().BeFalse();
        harness.Send.IsEffectivelyEnabled.Should().BeFalse();
        harness.Status.Should().Be("Thinking…");
        harness.Entries.Should().HaveCount(1);

        client.Release(FakeChatClient.Text("done"));
        await Ui.WaitUntilAsync(() => harness.Entries.Count == 2);

        harness.Input.IsEffectivelyEnabled.Should().BeTrue();
        harness.Input.IsFocused.Should().BeTrue();
    });

    [TestMethod]
    public Task FailedTurn_WithAnEmptyInputBox_PutsThePromptBackWithTheCaretAtTheEnd() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With();

        await harness.AskAsync("Set x to 2");

        harness.Input.Text.Should().Be("Set x to 2");
        harness.Input.CaretIndex.Should().Be("Set x to 2".Length);
        harness.Status.Should().Be("Last turn failed.");
        harness.Entries[^1].Shows("That turn failed").Should().BeTrue();
    });

    [TestMethod]
    public Task NoSession_Always_DisablesSending() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);

        harness.Panel.SetUnavailable("No API key.");
        Ui.Settle();

        harness.Status.Should().Be("No API key.");
        harness.Panel.IsReady.Should().BeFalse();
        harness.Input.IsEffectivelyEnabled.Should().BeFalse();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task AttachSession_WithEarlierTurns_ShowsThemInPlaceOfTheOldOnes() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.WithReplies(1);
        await harness.AskAsync("old");
        var other = new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("other reply")));
        await other.SendAsync("other prompt", "");

        harness.Panel.AttachSession(other);
        Ui.Settle();

        harness.Entries.Should().HaveCount(2);
        harness.Panel.Shows("other reply").Should().BeTrue();
        harness.Panel.Shows("old").Should().BeFalse();
    });

    [TestMethod]
    public Task Dispose_WithATurnInFlight_LetsItFinishWithoutTouchingThePanel() => Ui.RunAsync(async () =>
    {
        var client = new HeldChatClient();
        var harness = PanelHarness.With(client);
        harness.Input.Focus();
        harness.Window.KeyTextInput("hello");
        harness.Window.Press(PhysicalKey.Enter);

        harness.Dispose();
        client.Release(FakeChatClient.Text("late"));
        await Ui.WaitUntilAsync(() => !harness.Panel.Controller.IsSending);

        harness.Panel.All<MarkdownViewer>().Should().BeEmpty();
        harness.Session.Turns.Should().HaveCount(2);
    });

    [TestMethod]
    public Task HostDataContext_Always_IsLeftToTheHost() => Ui.RunAsync(() =>
    {
        using var harness = PanelHarness.WithReplies(1);
        var context = new object();

        harness.Window.DataContext = context;

        harness.Panel.DataContext.Should().BeSameAs(context);
        harness.Status.Should().Be("Ready.");
        return Task.CompletedTask;
    });
}
