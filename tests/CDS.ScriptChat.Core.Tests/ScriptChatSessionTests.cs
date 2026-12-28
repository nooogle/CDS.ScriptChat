using AwesomeAssertions;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("Session")]
public sealed class ScriptChatSessionTests
{
    private const string SampleScript = "var x = 1;";

    [TestMethod]
    public async Task SendAsync_QuestionWithNoImpliedChange_ReturnsTextWithoutProposal()
    {
        var client = new FakeChatClient(FakeChatClient.Text("The contour count dropped because the threshold rose."));
        var session = new ScriptChatSession(client);

        var result = await session.SendAsync("Why did the contour count drop?", SampleScript);

        result.Text.Should().Be("The contour count dropped because the threshold rose.");
        result.Proposal.Should().BeNull();
        result.ProposedEdit.Should().BeFalse();
    }

    [TestMethod]
    public async Task SendAsync_QuestionWithNoImpliedChange_RecordsNoPendingEditOnTheTurn()
    {
        var client = new FakeChatClient(FakeChatClient.Text("No change needed."));
        var session = new ScriptChatSession(client);

        await session.SendAsync("What does this script do?", SampleScript);

        var assistantTurn = session.Turns.Last();
        assistantTurn.Role.Should().Be(ChatTurnRole.Assistant);
        assistantTurn.HasProposedEdit.Should().BeFalse();
        assistantTurn.Disposition.Should().Be(EditDisposition.None);
    }

    [TestMethod]
    public async Task SendAsync_ModelCallsProposeScriptEdit_CapturesProposalAsPendingReview()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
            {
                ["newScript"] = "var x = 2;",
                ["summary"] = "Bump x to 2",
            }),
            FakeChatClient.Text("I have bumped x to 2."));

        var session = new ScriptChatSession(client);

        var result = await session.SendAsync("Set x to 2", SampleScript);

        result.ProposedEdit.Should().BeTrue();
        result.Proposal!.ProposedCode.Should().Be("var x = 2;");
        result.Proposal.Summary.Should().Be("Bump x to 2");

        var assistantTurn = session.Turns.Last();
        assistantTurn.ProposedCode.Should().Be("var x = 2;");
        assistantTurn.Disposition.Should().Be(EditDisposition.PendingReview);
    }

    [TestMethod]
    public async Task SendAsync_ModelCallsProposeScriptPatch_CapturesProposalAsPendingReview()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
            {
                ["hunks"] = new[]
                {
                    new Dictionary<string, object?> { ["oldText"] = "var x = 1;", ["newText"] = "var x = 2;" },
                },
                ["summary"] = "Bump x to 2",
            }),
            FakeChatClient.Text("I have bumped x to 2."));

        var session = new ScriptChatSession(client);

        var result = await session.SendAsync("Set x to 2", SampleScript);

        result.ProposedEdit.Should().BeTrue();
        result.Proposal.Should().BeNull();
        result.PatchProposal!.Hunks.Should().ContainSingle()
            .Which.Should().Be(new ScriptEditHunk("var x = 1;", "var x = 2;"));
        result.PatchProposal.Summary.Should().Be("Bump x to 2");

        var assistantTurn = session.Turns.Last();
        assistantTurn.ProposedCode.Should().BeNull();
        assistantTurn.ProposedHunks.Should().ContainSingle()
            .Which.Should().Be(new ScriptEditHunk("var x = 1;", "var x = 2;"));
        assistantTurn.Disposition.Should().Be(EditDisposition.PendingReview);
    }

    [TestMethod]
    public async Task SendAsync_ModelCallsProposeScriptPatchWithNoHunks_RecordsNoPendingEdit()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
            {
                ["hunks"] = Array.Empty<Dictionary<string, object?>>(),
                ["summary"] = "Nothing to change",
            }),
            FakeChatClient.Text("Never mind, no change needed."));

        var session = new ScriptChatSession(client);

        var result = await session.SendAsync("Set x to 2", SampleScript);

        result.ProposedEdit.Should().BeFalse();
        session.Turns.Last().Disposition.Should().Be(EditDisposition.None);
    }

    [TestMethod]
    public async Task SendAsync_ModelCallsProposeScriptPatchWithAnUnmatchedHunk_RecordsNoPendingEdit()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
            {
                ["hunks"] = new[]
                {
                    new Dictionary<string, object?> { ["oldText"] = "var x = 99;", ["newText"] = "var x = 2;" },
                },
                ["summary"] = "Bump x to 2",
            }),
            FakeChatClient.Text("Let me look at the script again."));

        var session = new ScriptChatSession(client);

        var result = await session.SendAsync("Set x to 2", SampleScript);

        // The hunk's old text is not in SampleScript, so the tool call is rejected rather than
        // captured as a proposal — the model sees the rejection and can retry within the turn.
        result.ProposedEdit.Should().BeFalse();
        session.Turns.Last().Disposition.Should().Be(EditDisposition.None);
    }

    [TestMethod]
    public async Task SendAsync_ModelCallsLookupSymbol_ResolvesViaProviderAndRecordsIt()
    {
        var provider = new StubSymbolLookupProvider(new Dictionary<string, SymbolLookupResult>
        {
            ["FindContours"] = new()
            {
                Signature = "void Cv2.FindContours(InputOutputArray image, out Point[][] contours, ...)",
                Namespace = "OpenCvSharp",
                XmlDocSummary = "Finds contours in a binary image.",
            },
        });

        var client = new FakeChatClient(
            FakeChatClient.ToolCall("lookup_symbol", new Dictionary<string, object?>
            {
                ["symbolName"] = "FindContours",
                ["containingType"] = "Cv2",
            }),
            FakeChatClient.Text("FindContours takes an InputOutputArray."));

        var session = new ScriptChatSession(client, new ScriptChatSessionOptions { SymbolLookup = provider });

        var result = await session.SendAsync("What are the parameters of FindContours?", SampleScript);

        provider.Calls.Should().ContainSingle()
            .Which.Should().Be(("FindContours", "Cv2"));
        result.SymbolsLookedUp.Should().ContainSingle().Which.Should().Be("Cv2.FindContours");
    }

    [TestMethod]
    public async Task SendAsync_UnknownSymbol_ReportsMissWithoutThrowing()
    {
        var provider = new StubSymbolLookupProvider([]);

        var client = new FakeChatClient(
            FakeChatClient.ToolCall("lookup_symbol", new Dictionary<string, object?>
            {
                ["symbolName"] = "NoSuchThing",
            }),
            FakeChatClient.Text("I could not find that symbol."));

        var session = new ScriptChatSession(client, new ScriptChatSessionOptions { SymbolLookup = provider });

        var result = await session.SendAsync("What is NoSuchThing?", SampleScript);

        result.Text.Should().Be("I could not find that symbol.");
        result.SymbolsLookedUp.Should().ContainSingle().Which.Should().Be("NoSuchThing");
    }

    [TestMethod]
    public async Task SendAsync_WithARealSymbolProvider_ExposesAllThreeToolsToTheModel()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Fine."));
        var session = new ScriptChatSession(client, new ScriptChatSessionOptions
        {
            SymbolLookup = new StubSymbolLookupProvider([]),
        });

        await session.SendAsync("Hello", SampleScript);

        client.LastOptions!.Tools!.Select(t => t.Name)
            .Should().BeEquivalentTo(["lookup_symbol", "propose_script_edit", "propose_script_patch"]);
    }

    [TestMethod]
    public async Task SendAsync_NoSymbolProviderWired_DoesNotAdvertiseLookupSymbol()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Fine."));
        var session = new ScriptChatSession(client);

        await session.SendAsync("Hello", SampleScript);

        // Advertising a lookup that answers "not found" to everything is worse than not having
        // one: the model calls it, disbelieves the answer, and decides the host's API isn't real.
        client.LastOptions!.Tools!.Select(t => t.Name)
            .Should().BeEquivalentTo(["propose_script_edit", "propose_script_patch"]);
    }

    [TestMethod]
    public async Task SendAsync_NoSymbolProviderWired_LeavesTheLookupRuleOutOfTheSystemPrompt()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Fine."));
        var session = new ScriptChatSession(client);

        await session.SendAsync("Hello", SampleScript);

        // The prompt must not instruct the model to lean on a tool it was never given.
        client.ReceivedRequests[0][0].Text.Should().NotContain("lookup_symbol");
    }

    [TestMethod]
    public async Task SendAsync_FirstTurn_SendsOrientationBlurbInSystemPrompt()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Understood."));
        var session = new ScriptChatSession(client, new ScriptChatSessionOptions
        {
            OrientationBlurb = "Scripts use a pull-based two-script model.",
        });

        await session.SendAsync("Hello", SampleScript);

        var systemMessage = client.ReceivedRequests[0].First(m => m.Role == ChatRole.System);
        systemMessage.Text.Should().Contain("Scripts use a pull-based two-script model.");
    }

    [TestMethod]
    public async Task SendAsync_Always_IncludesTheCurrentScriptInTheUserTurn()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Fine."));
        var session = new ScriptChatSession(client);

        await session.SendAsync("Explain this", "var answer = 42;");

        var userMessage = client.ReceivedRequests[0].Last(m => m.Role == ChatRole.User);
        userMessage.Text.Should().Contain("var answer = 42;").And.Contain("Explain this");
    }

    [TestMethod]
    public async Task SendAsync_SecondTurn_ReusesTheExistingHistoryWithOneSystemPrompt()
    {
        var client = new FakeChatClient(
            FakeChatClient.Text("First answer."),
            FakeChatClient.Text("Second answer."));

        var session = new ScriptChatSession(client);

        await session.SendAsync("First question", SampleScript);
        await session.SendAsync("Second question", SampleScript);

        client.ReceivedRequests[1].Count(m => m.Role == ChatRole.System).Should().Be(1);
        client.ReceivedRequests[1].Count.Should().BeGreaterThan(client.ReceivedRequests[0].Count);
    }

    [TestMethod]
    public async Task SendAsync_EmptyUserMessage_Throws()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Unused."));
        var session = new ScriptChatSession(client);

        var act = async () => await session.SendAsync("   ", SampleScript);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task SetEditDisposition_AcceptedOnProposingTurn_UpdatesTheTurn()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
            {
                ["newScript"] = "var x = 2;",
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        var turnIndex = session.Turns.Count - 1;
        session.SetEditDisposition(turnIndex, EditDisposition.Accepted);

        session.Turns[turnIndex].Disposition.Should().Be(EditDisposition.Accepted);
    }

    [TestMethod]
    public async Task SetEditDisposition_TurnWithNoProposal_Throws()
    {
        var client = new FakeChatClient(FakeChatClient.Text("Just prose."));
        var session = new ScriptChatSession(client);
        await session.SendAsync("A question", SampleScript);

        var act = () => session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Accepted);

        act.Should().Throw<InvalidOperationException>();
    }

    [TestMethod]
    public async Task SetEditDisposition_PendingReview_ThrowsBecauseItIsNotAUserDecision()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
            {
                ["newScript"] = "var x = 2;",
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        var act = () => session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.PendingReview);

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public async Task SetEditDisposition_Accepted_TellsTheModelInTheNextUserMessage()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
            {
                ["newScript"] = "var x = 2;",
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Sure, anything else?"));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Accepted);
        await session.SendAsync("Thanks", "var x = 2;");

        client.ReceivedRequests[2][^1].Role.Should().Be(ChatRole.User);
        client.ReceivedRequests[2][^1].Text.Should().Contain("The user accepted the edit you proposed (Bump x).");
    }

    [TestMethod]
    public async Task SetEditDisposition_Rejected_TellsTheModelInTheNextUserMessage()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
            {
                ["newScript"] = "var x = 2;",
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Understood, keeping it as is."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Rejected);
        await session.SendAsync("Actually leave it", SampleScript);

        client.ReceivedRequests[2][^1].Role.Should().Be(ChatRole.User);
        client.ReceivedRequests[2][^1].Text.Should().Contain("The user rejected the edit you proposed (Bump x).");
    }

    [TestMethod]
    public async Task SetEditDisposition_AcceptedOnPatchProposingTurn_UpdatesTheTurn()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
            {
                ["hunks"] = new[]
                {
                    new Dictionary<string, object?> { ["oldText"] = "var x = 1;", ["newText"] = "var x = 2;" },
                },
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        var turnIndex = session.Turns.Count - 1;
        session.SetEditDisposition(turnIndex, EditDisposition.Accepted);

        session.Turns[turnIndex].Disposition.Should().Be(EditDisposition.Accepted);
    }

    [TestMethod]
    public async Task SetEditDisposition_AcceptedOnPatchProposal_TellsTheModelInTheNextUserMessage()
    {
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("propose_script_patch", new Dictionary<string, object?>
            {
                ["hunks"] = new[]
                {
                    new Dictionary<string, object?> { ["oldText"] = "var x = 1;", ["newText"] = "var x = 2;" },
                },
                ["summary"] = "Bump x",
            }),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Sure, anything else?"));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);

        session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Accepted);
        await session.SendAsync("Thanks", "var x = 2;");

        client.ReceivedRequests[2][^1].Role.Should().Be(ChatRole.User);
        client.ReceivedRequests[2][^1].Text.Should().Contain("The user accepted the edit you proposed (Bump x).");
    }

    [TestMethod]
    [DataRow(EditDisposition.Accepted)]
    [DataRow(EditDisposition.Rejected)]
    public async Task SetEditDisposition_AfterTheEditWasSent_LeavesTheSentHistoryAlone(EditDisposition disposition)
    {
        // Claude refuses a conversation whose earlier messages have been changed (D38).
        var client = new FakeChatClient(
            ProposeBumpX(),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Sure, anything else?"));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);
        var sentResult = GetToolResultTexts(client.ReceivedRequests[1]).Single();

        session.SetEditDisposition(session.Turns.Count - 1, disposition);
        await session.SendAsync("Thanks", SampleScript);

        GetToolResultTexts(client.ReceivedRequests[2]).Should().ContainSingle().Which.Should().Be(sentResult);
        sentResult.Should().Contain("not applied until they accept it");
    }

    [TestMethod]
    public async Task SetEditDisposition_OnceTold_IsNotRepeatedInLaterMessages()
    {
        var client = new FakeChatClient(
            ProposeBumpX(),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Sure."),
            FakeChatClient.Text("Still here."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);
        session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Accepted);
        await session.SendAsync("Thanks", "var x = 2;");
        await session.SendAsync("One more thing", "var x = 2;");

        client.ReceivedRequests[3][^1].Text.Should().NotContain("edit you proposed");
    }

    [TestMethod]
    public async Task Reset_WithADecisionNotYetSent_DropsIt()
    {
        var client = new FakeChatClient(
            ProposeBumpX(),
            FakeChatClient.Text("Done."),
            FakeChatClient.Text("Hello."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("Set x to 2", SampleScript);
        session.SetEditDisposition(session.Turns.Count - 1, EditDisposition.Accepted);
        session.Reset();
        await session.SendAsync("Hello", SampleScript);

        client.ReceivedRequests[2][^1].Text.Should().NotContain("edit you proposed");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(" ")]
    public async Task SendAsync_LookupWithoutASymbolName_TellsTheModelWithoutAskingTheHost(string? symbolName)
    {
        var provider = new StubSymbolLookupProvider([]);
        var client = new FakeChatClient(
            FakeChatClient.ToolCall("lookup_symbol", new Dictionary<string, object?> { ["symbolName"] = symbolName }),
            FakeChatClient.Text("Which symbol?"));

        var session = new ScriptChatSession(client, new ScriptChatSessionOptions { SymbolLookup = provider });
        var result = await session.SendAsync("Look it up", SampleScript);

        provider.Calls.Should().BeEmpty();
        result.SymbolsLookedUp.Should().BeEmpty();
        GetToolResultTexts(client.ReceivedRequests[1]).Should().ContainSingle()
            .Which.Should().Contain("No symbol name was given");
    }

    private static ChatResponse ProposeBumpX() =>
        FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
        {
            ["newScript"] = "var x = 2;",
            ["summary"] = "Bump x",
        });

    private static IEnumerable<string?> GetToolResultTexts(IEnumerable<ChatMessage> messages) =>
        messages
            .Where(m => m.Role == ChatRole.Tool)
            .SelectMany(m => m.Contents)
            .OfType<FunctionResultContent>()
            .Select(c => c.Result?.ToString());

    [TestMethod]
    public async Task Reset_AfterATurn_ClearsTranscriptAndStartsAFreshSystemPrompt()
    {
        var client = new FakeChatClient(
            FakeChatClient.Text("First."),
            FakeChatClient.Text("Second."));

        var session = new ScriptChatSession(client);
        await session.SendAsync("First question", SampleScript);

        session.Reset();

        session.Turns.Should().BeEmpty();

        await session.SendAsync("Second question", SampleScript);

        // A fresh conversation, not a continuation: system prompt plus the one user turn.
        client.ReceivedRequests[1].Should().HaveCount(2);
    }
}
