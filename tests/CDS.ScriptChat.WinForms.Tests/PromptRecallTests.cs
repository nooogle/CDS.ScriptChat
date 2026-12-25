using System.Reflection;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;
using CDS.ScriptChat.WinForms;

namespace CDS.ScriptChat.WinForms.Tests;

/// <summary>
/// Up and Down in the input box walk back and forth through the prompts of the attached
/// conversation, and Down past the newest one brings back what the user had typed.
/// </summary>
[TestClass]
[TestCategory("PromptRecall")]
public sealed class PromptRecallTests
{
    [TestMethod]
    public async Task Up_WalksBackThroughEarlierPrompts_AndStopsAtTheOldest()
    {
        using var panel = await CreatePanelAsync("first", "second");
        var input = FindInputBox(panel);

        panel.TryRecallPrompt(Keys.Up).Should().BeTrue();
        input.Text.Should().Be("second");
        input.SelectionStart.Should().Be("second".Length);

        panel.TryRecallPrompt(Keys.Up).Should().BeTrue();
        input.Text.Should().Be("first");

        panel.TryRecallPrompt(Keys.Up).Should().BeFalse();
        input.Text.Should().Be("first");
    }

    [TestMethod]
    public async Task Down_PastTheNewestPrompt_RestoresTheDraft()
    {
        using var panel = await CreatePanelAsync("first", "second");
        var input = FindInputBox(panel);
        input.Text = "half-typed";

        panel.TryRecallPrompt(Keys.Up);
        panel.TryRecallPrompt(Keys.Up);
        panel.TryRecallPrompt(Keys.Down).Should().BeTrue();
        input.Text.Should().Be("second");

        panel.TryRecallPrompt(Keys.Down).Should().BeTrue();
        input.Text.Should().Be("half-typed");
    }

    [TestMethod]
    public async Task Down_WithNoRecallUnderWay_IsLeftToTheTextBox()
    {
        using var panel = await CreatePanelAsync("first");

        panel.TryRecallPrompt(Keys.Down).Should().BeFalse();
    }

    [TestMethod]
    public async Task Up_WithConsecutiveDuplicates_ShowsThePromptOnce()
    {
        using var panel = await CreatePanelAsync("first", "again", "again");
        var input = FindInputBox(panel);

        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("again");

        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("first");
    }

    [TestMethod]
    public async Task ArrowKeys_AwayFromTheEdgeLine_MoveTheCaretInstead()
    {
        using var panel = await CreatePanelAsync("first", "line one\r\nline two");
        var input = FindInputBox(panel);
        panel.TryRecallPrompt(Keys.Up);

        // The caret is at the end, on the second line, so Up belongs to the text box.
        panel.TryRecallPrompt(Keys.Up).Should().BeFalse();

        input.SelectionStart = 0;
        panel.TryRecallPrompt(Keys.Down).Should().BeFalse();
        input.Text.Should().Be("line one\r\nline two");

        panel.TryRecallPrompt(Keys.Up).Should().BeTrue();
        input.Text.Should().Be("first");
    }

    [TestMethod]
    [DataRow(Keys.Shift | Keys.Up)]
    [DataRow(Keys.Control | Keys.Up)]
    public async Task Up_WithAModifier_IsLeftToTheTextBox(Keys keyData)
    {
        using var panel = await CreatePanelAsync("first");

        panel.TryRecallPrompt(keyData).Should().BeFalse();
        FindInputBox(panel).Text.Should().BeEmpty();
    }

    [TestMethod]
    public async Task EditingARecalledPrompt_MakesItTheNewDraft()
    {
        using var panel = await CreatePanelAsync("first", "second");
        var input = FindInputBox(panel);
        panel.TryRecallPrompt(Keys.Up);
        input.Text = "second, tweaked";

        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("second");

        panel.TryRecallPrompt(Keys.Down);
        input.Text.Should().Be("second, tweaked");
    }

    [TestMethod]
    public async Task Sending_ARecalledPrompt_StartsRecallAgainFromTheNewest()
    {
        using var panel = await CreatePanelAsync(spareReplies: 1, "first", "second");
        var input = FindInputBox(panel);
        panel.TryRecallPrompt(Keys.Up);
        panel.TryRecallPrompt(Keys.Up);

        await panel.SendCurrentInputAsync();

        panel.TryRecallPrompt(Keys.Down).Should().BeFalse();
        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("first");
        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("second");
    }

    [TestMethod]
    public async Task AttachingAnotherSession_RecallsOnlyThatSessionsPrompts()
    {
        using var panel = await CreatePanelAsync("first", "second");
        panel.TryRecallPrompt(Keys.Up);

        panel.AttachSession(new ScriptChatSession(new FakeChatClient()));

        panel.TryRecallPrompt(Keys.Down).Should().BeFalse();
        panel.TryRecallPrompt(Keys.Up).Should().BeFalse();
    }

    [TestMethod]
    public async Task AttachingAnotherSessionMidRecall_PutsTheDraftBack()
    {
        using var panel = await CreatePanelAsync("first");
        var input = FindInputBox(panel);
        input.Text = "half-typed";
        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("first");

        panel.AttachSession(new ScriptChatSession(new FakeChatClient()));

        input.Text.Should().Be("half-typed");
    }

    [TestMethod]
    public async Task AttachingAnotherSession_KeepsARecalledPromptTheUserHasEdited()
    {
        using var panel = await CreatePanelAsync("first");
        var input = FindInputBox(panel);
        panel.TryRecallPrompt(Keys.Up);
        input.Text = "first, tweaked";

        panel.AttachSession(new ScriptChatSession(new FakeChatClient()));

        input.Text.Should().Be("first, tweaked");
    }

    [TestMethod]
    public async Task PressingUpInTheInputBox_RecallsAndSwallowsTheKey()
    {
        using var panel = await CreatePanelAsync("first");
        var input = FindInputBox(panel);
        var key = new KeyEventArgs(Keys.Up);

        // Raised on the control itself, so the Designer's event wiring is covered too.
        typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(input, [key]);

        input.Text.Should().Be("first");
        key.Handled.Should().BeTrue();
    }

    [TestMethod]
    public async Task Up_AfterAFailedTurn_SkipsThePromptAlreadyPutBack()
    {
        using var panel = await CreatePanelAsync("first");
        await SendAsync(panel, "fails");
        var input = FindInputBox(panel);
        input.Text.Should().Be("fails");

        panel.TryRecallPrompt(Keys.Up);
        input.Text.Should().Be("first");
    }

    [TestMethod]
    public async Task ResettingTheSessionMidRecall_DoesNotReachForPromptsThatAreGone()
    {
        using var panel = new ScriptChatPanel { ScriptTextProvider = () => "var x = 1;" };
        var session = new ScriptChatSession(
            new FakeChatClient(FakeChatClient.Text("ok"), FakeChatClient.Text("ok")));
        panel.AttachSession(session);
        await SendAsync(panel, "first");
        await SendAsync(panel, "second");
        panel.TryRecallPrompt(Keys.Up).Should().BeTrue();

        session.Reset();

        panel.TryRecallPrompt(Keys.Up).Should().BeFalse();
    }

    private static Task<ScriptChatPanel> CreatePanelAsync(params string[] prompts) =>
        CreatePanelAsync(spareReplies: 0, prompts);

    private static async Task<ScriptChatPanel> CreatePanelAsync(int spareReplies, params string[] prompts)
    {
        var replies = Enumerable.Range(0, prompts.Length + spareReplies)
            .Select(_ => FakeChatClient.Text("ok"))
            .ToArray();
        var panel = new ScriptChatPanel { ScriptTextProvider = () => "var x = 1;" };
        panel.AttachSession(new ScriptChatSession(new FakeChatClient(replies)));

        foreach (var prompt in prompts)
        {
            await SendAsync(panel, prompt);
        }

        return panel;
    }

    private static async Task SendAsync(ScriptChatPanel panel, string prompt)
    {
        FindInputBox(panel).Text = prompt;
        await panel.SendCurrentInputAsync();
    }

    private static TextBoxBase FindInputBox(ScriptChatPanel panel) =>
        panel.Controls.Find("_inputTextBox", searchAllChildren: true).OfType<TextBoxBase>().Single();
}
