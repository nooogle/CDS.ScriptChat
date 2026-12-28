using System.Collections.Specialized;

using AwesomeAssertions;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("ChatController")]
public sealed class ScriptChatControllerTests
{
    private const string OriginalScript = "var x = 1;";
    private const string ProposedScript = "var x = 2;";
    private const string WaitingStatus = "Accept or reject the edit to continue.";

    [TestMethod]
    public void NewController_IsNotConfiguredAndCannotSend()
    {
        using var controller = new ScriptChatController();

        controller.StatusText.Should().Be("Not configured.");
        controller.IsReady.Should().BeFalse();
        controller.CanSend.Should().BeFalse();
        controller.CanDecide.Should().BeFalse();
    }

    [TestMethod]
    public void ScriptTextProvider_SetAfterTheSession_MakesTheControllerReady()
    {
        using var controller = new ScriptChatController();
        controller.AttachSession(new ScriptChatSession(new FakeChatClient()));
        controller.StatusText.Should().Be("No script source configured.");
        var changed = RecordChanges(controller);

        controller.ScriptTextProvider = () => OriginalScript;

        controller.CanSend.Should().BeTrue();
        controller.StatusText.Should().Be("Ready.");
        changed.Should().Contain(nameof(ScriptChatController.CanSend));
    }

    [TestMethod]
    public async Task Send_Answered_ShowsBothTurnsAndClearsTheInput()
    {
        using var controller = CreateController(FakeChatClient.Text("Because."));
        controller.InputText = "  Why?  ";

        (await controller.SendAsync()).Should().BeTrue();

        controller.Transcript.Select(entry => entry.Turn.Text).Should().Equal("Why?", "Because.");
        controller.Transcript.Select(entry => entry.Caption).Should().Equal("You", "Assistant");
        controller.InputText.Should().BeEmpty();
        controller.StatusText.Should().Be("Ready.");
        controller.CanSend.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task Send_BlankInput_DoesNothing(string input)
    {
        using var controller = CreateController(FakeChatClient.Text("ok"));
        controller.InputText = input;

        (await controller.SendAsync()).Should().BeFalse();

        controller.Transcript.Should().BeEmpty();
        controller.InputText.Should().Be(input);
    }

    [TestMethod]
    public async Task Send_WhileATurnIsInFlight_IsIgnored()
    {
        var held = new HeldChatClient();
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };
        controller.AttachSession(new ScriptChatSession(held));
        controller.InputText = "first";
        var send = controller.SendAsync();
        controller.InputText = "second";

        controller.IsSending.Should().BeTrue();
        controller.CanSend.Should().BeFalse();
        controller.StatusText.Should().Be("Thinking…");
        await controller.SendAsync();

        controller.Transcript.Should().ContainSingle();
        controller.InputText.Should().Be("second");
        held.Release(FakeChatClient.Text("ok"));
        await send;
        controller.IsSending.Should().BeFalse();
    }

    [TestMethod]
    public async Task Send_Fails_ReportsItAndPutsThePromptBack()
    {
        using var controller = CreateController();
        controller.InputText = "Why?";

        await controller.SendAsync();

        controller.Transcript.Should().HaveCount(2);
        controller.Transcript[1].IsError.Should().BeTrue();
        controller.Transcript[1].Turn.Text.Should().StartWith("That turn failed: ");
        controller.InputText.Should().Be("Why?");
        controller.StatusText.Should().Be("Last turn failed.");
        controller.CanSend.Should().BeTrue();
    }

    [TestMethod]
    public async Task Send_FailsAfterTheUserTypedSomethingElse_KeepsTheNewText()
    {
        using var controller = CreateController();
        controller.ScriptTextProvider = () =>
        {
            controller.InputText = "never mind";
            return OriginalScript;
        };
        controller.InputText = "Why?";

        await controller.SendAsync();

        controller.InputText.Should().Be("never mind");
    }

    [TestMethod]
    public async Task Send_ScriptProviderThrows_IsReportedAsAFailedTurn()
    {
        using var controller = CreateController(FakeChatClient.Text("ok"));
        controller.ScriptTextProvider = () => throw new InvalidOperationException("editor closed");
        controller.InputText = "Why?";

        await controller.SendAsync();

        controller.Transcript.Should().ContainSingle().Which.IsError.Should().BeTrue();
        controller.InputText.Should().Be("Why?");
        controller.CanSend.Should().BeTrue();
    }

    [TestMethod]
    public async Task Send_AnotherSessionAttachedMidTurn_ShowsTheReplyOnlyInItsOwnConversation()
    {
        var held = new HeldChatClient();
        var sent = new ScriptChatSession(held);
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };
        controller.AttachSession(sent);
        controller.InputText = "Why?";

        var send = controller.SendAsync();
        controller.AttachSession(new ScriptChatSession(new FakeChatClient()));
        held.Release(FakeChatClient.Text("Because."));
        await send;

        controller.Transcript.Should().BeEmpty();
        controller.CanSend.Should().BeTrue();
        controller.AttachSession(sent);
        controller.Transcript.Select(entry => entry.Turn.Text).Should().Equal("Why?", "Because.");
    }

    [TestMethod]
    public async Task Send_SameSessionReattachedMidTurn_ShowsTheReplyOnce()
    {
        var held = new HeldChatClient();
        var session = new ScriptChatSession(held);
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };
        controller.AttachSession(session);
        controller.InputText = "Why?";

        var send = controller.SendAsync();
        controller.AttachSession(session);
        held.Release(FakeChatClient.Text("Because."));
        await send;

        controller.Transcript.Select(entry => entry.Turn.Text).Should().Equal("Why?", "Because.");
    }

    [TestMethod]
    public void Send_SessionReattachedAfterTheReplyButBeforeTheUiHeard_ShowsTheReplyOnce()
    {
        var held = new HeldChatClient();
        var session = new ScriptChatSession(held);
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };
        controller.AttachSession(session);
        controller.InputText = "Why?";

        var uiThread = new QueueingSynchronizationContext();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(uiThread);
        try
        {
            var send = controller.SendAsync();
            held.Release(FakeChatClient.Text("Because."));
            SpinWait.SpinUntil(() => session.Turns.Count == 2, TimeSpan.FromSeconds(10)).Should().BeTrue();

            controller.AttachSession(new ScriptChatSession(new FakeChatClient()));
            controller.AttachSession(session);
            uiThread.RunUntilComplete(send);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        controller.Transcript.Select(entry => entry.Turn.Text).Should().Equal("Why?", "Because.");
    }

    [TestMethod]
    public async Task Send_ProposesAnEdit_ShowsTheDiffAndWaitsForADecision()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));

        await SendAsync(controller, "Set x to 2");

        controller.CanDecide.Should().BeTrue();
        controller.CanSend.Should().BeFalse();
        controller.StatusText.Should().Be(WaitingStatus);
        var entry = controller.Transcript[^1];
        entry.Caption.Should().Be("Assistant · proposed an edit — Bump x");
        entry.DiffBlocks.Should().ContainSingle().Which.Should().Equal(
            new ScriptDiffLine(ScriptDiffLineKind.Removed, OriginalScript),
            new ScriptDiffLine(ScriptDiffLineKind.Added, ProposedScript));
    }

    [TestMethod]
    public async Task Send_ProposalIdenticalToTheScript_SaysSoInsteadOfShowingADiff()
    {
        using var controller = CreateController(ProposeEdit(OriginalScript), FakeChatClient.Text("Done."));

        await SendAsync(controller, "Set x to 1");

        controller.Transcript[^1].ProposalChangesNothing.Should().BeTrue();
        controller.CanDecide.Should().BeTrue();
    }

    [TestMethod]
    public async Task Send_WithAProposalPending_IsIgnored()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        await SendAsync(controller, "Set x to 2");

        await SendAsync(controller, "And y");

        controller.Transcript.Should().HaveCount(2);
        controller.InputText.Should().Be("And y");
    }

    [TestMethod]
    public async Task AcceptEdit_WritesTheScriptAndReplacesTheEntry()
    {
        var written = new List<string>();
        using var controller = CreateController(ProposeEdit("var x = 2;\nvar y = 3;"), FakeChatClient.Text("Done."));
        controller.ScriptTextSetter = written.Add;
        ScriptEditAcceptedEventArgs? accepted = null;
        controller.EditAccepted += (_, e) => accepted = e;
        await SendAsync(controller, "Set x to 2");
        var actions = RecordTranscriptChanges(controller);

        controller.AcceptEdit();

        written.Should().Equal($"var x = 2;{Environment.NewLine}var y = 3;");
        accepted!.Summary.Should().Be("Bump x");
        actions.Should().Equal(NotifyCollectionChangedAction.Replace);
        controller.Transcript[^1].Caption.Should().Be("Assistant · edit accepted — Bump x");
        controller.StatusText.Should().Be("Edit applied.");
        controller.CanDecide.Should().BeFalse();
        controller.CanSend.Should().BeTrue();
    }

    [TestMethod]
    public async Task RejectEdit_LeavesTheScriptAloneAndReplacesTheEntry()
    {
        var written = new List<string>();
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        controller.ScriptTextSetter = written.Add;
        await SendAsync(controller, "Set x to 2");

        controller.RejectEdit();

        written.Should().BeEmpty();
        controller.Transcript[^1].Turn.Disposition.Should().Be(EditDisposition.Rejected);
        controller.StatusText.Should().Be("Edit rejected.");
        controller.CanSend.Should().BeTrue();
    }

    [TestMethod]
    public async Task AcceptEdit_NoSetter_LeavesTheEditPending()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        await SendAsync(controller, "Set x to 2");

        controller.AcceptEdit();

        controller.CanDecide.Should().BeTrue();
        controller.StatusText.Should().StartWith("No editor is wired up");
    }

    [TestMethod]
    public async Task AcceptEdit_SetterThrows_LeavesTheEditPending()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        controller.ScriptTextSetter = _ => throw new InvalidOperationException("read-only");
        await SendAsync(controller, "Set x to 2");

        controller.AcceptEdit();

        controller.CanDecide.Should().BeTrue();
        controller.StatusText.Should().Be("Could not apply the edit: read-only");
    }

    [TestMethod]
    public async Task AcceptEdit_Patch_AppliesToTheScriptAsItIsNow()
    {
        var script = OriginalScript;
        using var controller = CreateController(ProposePatch(), FakeChatClient.Text("Done."));
        controller.ScriptTextProvider = () => script;
        controller.ScriptTextSetter = text => script = text;
        await SendAsync(controller, "Set x to 2");
        script = "// new comment\n" + OriginalScript;

        controller.AcceptEdit();

        script.Should().Be($"// new comment{Environment.NewLine}{ProposedScript}");
    }

    [TestMethod]
    public async Task AcceptEdit_PatchNoLongerApplies_LeavesTheScriptAndTheEditAlone()
    {
        var script = OriginalScript;
        using var controller = CreateController(ProposePatch(), FakeChatClient.Text("Done."));
        controller.ScriptTextProvider = () => script;
        controller.ScriptTextSetter = text => script = text;
        await SendAsync(controller, "Set x to 2");
        script = "something else";

        controller.AcceptEdit();

        script.Should().Be("something else");
        controller.CanDecide.Should().BeTrue();
        controller.StatusText.Should().StartWith("Could not apply the edit: ");
    }

    [TestMethod]
    public void Decisions_WithNothingPending_AreIgnored()
    {
        using var controller = CreateController();

        controller.AcceptEdit();
        controller.RejectEdit();

        controller.StatusText.Should().Be("Ready.");
    }

    [TestMethod]
    public async Task AttachSession_WithAPendingProposal_OffersTheDecision()
    {
        var session = new ScriptChatSession(new FakeChatClient(ProposeEdit(), FakeChatClient.Text("Done.")));
        await session.SendAsync("Set x to 2", OriginalScript);
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };

        controller.AttachSession(session);

        controller.Transcript.Should().HaveCount(2);
        controller.CanDecide.Should().BeTrue();
        controller.CanSend.Should().BeFalse();
        controller.StatusText.Should().Be(WaitingStatus);
    }

    [TestMethod]
    public async Task AttachSession_AwayFromAPendingProposal_IsReadyAgain()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        await SendAsync(controller, "Set x to 2");

        controller.AttachSession(new ScriptChatSession(new FakeChatClient()));

        controller.StatusText.Should().Be("Ready.");
    }

    [TestMethod]
    public async Task ScriptTextProvider_SetWithAProposalPending_SaysItIsWaiting()
    {
        var session = new ScriptChatSession(new FakeChatClient(ProposeEdit(), FakeChatClient.Text("Done.")));
        await session.SendAsync("Set x to 2", OriginalScript);
        using var controller = new ScriptChatController();
        controller.AttachSession(session);

        controller.ScriptTextProvider = () => OriginalScript;

        controller.StatusText.Should().Be(WaitingStatus);
    }

    [TestMethod]
    public async Task ClearTranscript_WithAProposalPending_IsReadyAgain()
    {
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        await SendAsync(controller, "Set x to 2");

        controller.ClearTranscript();

        controller.CanSend.Should().BeTrue();
        controller.StatusText.Should().Be("Ready.");
    }

    [TestMethod]
    public void Configure_UsableOptions_ShowsTheProviderAndKeepsShowingIt()
    {
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };

        controller.Configure(MakeOptions("a-key"), sessionOptions: null);
        controller.StatusText.Should().Be("Ready · Claude · some-model");
        controller.AttachSession(new ScriptChatSession(new FakeChatClient()));

        controller.StatusText.Should().Be("Ready · Claude · some-model");
    }

    [TestMethod]
    public void Configure_UnusableOptions_IsUnavailableWithTheReason()
    {
        using var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };

        controller.Configure(MakeOptions("a-key") with { Provider = ScriptChatProvider.Grok }, sessionOptions: null);

        controller.IsReady.Should().BeFalse();
        controller.StatusText.Should().Contain("Grok");
    }

    [TestMethod]
    public async Task Logging_AWholeTurn_NeverContainsContent()
    {
        using var logs = new CapturingLoggerProvider(LogLevel.Trace);
        using var controller = new ScriptChatController
        {
            LoggerFactory = logs,
            ScriptTextProvider = () => "var secretScript = 1;",
            ScriptTextSetter = _ => { },
        };
        controller.AttachSession(new ScriptChatSession(
            new FakeChatClient(ProposeEdit("var secretProposal = 2;"), FakeChatClient.Text("secretReply")),
            new ScriptChatSessionOptions { LoggerFactory = logs }));

        await SendAsync(controller, "secretPrompt");
        controller.RecallPrompt(PromptRecallDirection.Older);
        controller.AcceptEdit();

        logs.Entries.Should().NotBeEmpty();
        logs.Entries.Should().NotContain(entry => entry.ToString().Contains("secret"));
        controller.Transcript[^1].ToString().Should().NotContain("secret");
    }

    [TestMethod]
    public async Task Logging_HostSetterThrows_LogsItsTypeButNotItsMessage()
    {
        using var logs = new CapturingLoggerProvider();
        using var controller = CreateController(ProposeEdit(), FakeChatClient.Text("Done."));
        controller.LoggerFactory = logs;
        controller.ScriptTextSetter = script => throw new InvalidOperationException($"cannot parse {script}");
        await SendAsync(controller, "Set x to 2");

        controller.AcceptEdit();

        logs.Entries.Single(e => e.EventId.Name == "EditApplyFailed").Message.Should().Contain("ErrorType=InvalidOperationException");
        logs.Entries.Should().NotContain(e => e.ToString().Contains(ProposedScript));
    }

    [TestMethod]
    public void Logging_Unavailable_LogsTheLengthOfTheReasonOnly()
    {
        using var logs = new CapturingLoggerProvider();
        using var controller = new ScriptChatController { LoggerFactory = logs };

        controller.SetUnavailable("zebra");
        controller.Configure(MakeOptions("a-key") with { Provider = ScriptChatProvider.Grok }, sessionOptions: null);

        logs.Entries.First(e => e.EventId.Name == "PanelUnavailable").Message.Should().Contain("ReasonLength=5");
        logs.Entries.Should().NotContain(e => e.ToString().Contains("zebra"));
        var failure = logs.Entries.Single(e => e.EventId.Name == "PanelConfigurationFailed");
        failure.Message.Should().Contain("ErrorType=NotSupportedException");
        failure.Exception.Should().BeNull();
    }

    private static List<string?> RecordChanges(ScriptChatController controller)
    {
        var changed = new List<string?>();
        controller.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        return changed;
    }

    private static List<NotifyCollectionChangedAction> RecordTranscriptChanges(ScriptChatController controller)
    {
        var actions = new List<NotifyCollectionChangedAction>();
        ((INotifyCollectionChanged)controller.Transcript).CollectionChanged += (_, e) => actions.Add(e.Action);
        return actions;
    }

    private static ScriptChatClientOptions MakeOptions(string apiKey) => new()
    {
        Provider = ScriptChatProvider.Claude,
        ApiKey = apiKey,
        ModelId = "some-model",
    };

    private static ScriptChatController CreateController(params ChatResponse[] replies)
    {
        var controller = new ScriptChatController { ScriptTextProvider = () => OriginalScript };
        controller.AttachSession(new ScriptChatSession(new FakeChatClient(replies)));
        return controller;
    }

    private static Task SendAsync(ScriptChatController controller, string prompt)
    {
        controller.InputText = prompt;
        return controller.SendAsync();
    }

    private static ChatResponse ProposeEdit(string script = ProposedScript) =>
        FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
        {
            ["newScript"] = script,
            ["summary"] = "Bump x",
        });

    private static ChatResponse ProposePatch() =>
        FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
        {
            ["hunks"] = new[]
            {
                new Dictionary<string, object?> { ["oldText"] = OriginalScript, ["newText"] = ProposedScript },
            },
            ["summary"] = "Bump x",
        });
}
