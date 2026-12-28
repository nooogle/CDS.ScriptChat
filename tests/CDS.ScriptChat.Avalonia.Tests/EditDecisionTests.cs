using Avalonia.Controls;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>A proposed edit leaves the script alone until the user accepts it (D5).</summary>
[TestClass]
public sealed class EditDecisionTests
{
    [TestMethod]
    public Task ProposedEdit_BeforeADecision_ShowsADiffAndHoldsEverythingElse() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());

        await harness.AskAsync("Set x to 2");

        harness.Script.Should().Be(PanelHarness.OriginalScript);
        harness.Panel.All<DiffView>().Single().DiffText.Should().Be("- var x = 1;\n+ var x = 2;\n  var y = 1;");
        harness.Accept.IsEffectivelyEnabled.Should().BeTrue();
        harness.Reject.IsEffectivelyEnabled.Should().BeTrue();
        harness.Send.IsEffectivelyEnabled.Should().BeFalse();
        harness.Input.IsEffectivelyEnabled.Should().BeFalse();
        harness.Status.Should().Be("Accept or reject the edit to continue.");
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Accept_Clicked_AppliesTheEditAndReplacesItsEntry(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());
        ScriptEditAcceptedEventArgs? raised = null;
        harness.Panel.EditAccepted += (_, e) => raised = e;
        await harness.AskAsync("Set x to 2");

        harness.Window.Click(harness.Accept);

        harness.Script.Should().Be("var x = 2;\nvar y = 1;".ReplaceLineEndings());
        raised!.Summary.Should().Be("Bump x to 2");
        harness.Entries.Should().HaveCount(2);
        harness.Entries[1].Shows("edit accepted").Should().BeTrue();
        harness.Entries[1].All<DiffView>().Should().ContainSingle();
        harness.Accept.IsEffectivelyEnabled.Should().BeFalse();
        harness.Send.IsEffectivelyEnabled.Should().BeTrue();
    });

    [TestMethod]
    public Task Reject_Clicked_LeavesTheScriptAloneAndReplacesTheEntry() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());
        await harness.AskAsync("Set x to 2");

        harness.Window.Click(harness.Reject);

        harness.Script.Should().Be(PanelHarness.OriginalScript);
        harness.Entries.Should().HaveCount(2);
        harness.Entries[1].Shows("edit rejected").Should().BeTrue();
        harness.Status.Should().Be("Edit rejected.");
        harness.Send.IsEffectivelyEnabled.Should().BeTrue();
    });

    [TestMethod]
    public Task Accept_WhenTheHostCannotApplyIt_KeepsTheEditPending() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit());
        harness.Panel.ScriptTextSetter = _ => throw new InvalidOperationException("Editor is read-only.");
        await harness.AskAsync("Set x to 2");

        harness.Window.Click(harness.Accept);

        harness.Status.Should().Contain("Editor is read-only.");
        harness.Accept.IsEffectivelyEnabled.Should().BeTrue();
        harness.Entries[1].Shows("proposed an edit").Should().BeTrue();
    });

    [TestMethod]
    public Task ProposedEdit_IdenticalToTheScript_SaysSo() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(PanelHarness.ProposeEdit(newScript: PanelHarness.OriginalScript));

        await harness.AskAsync("Tidy it");

        harness.Panel.All<DiffView>().Should().BeEmpty();
        harness.Panel.Shows("identical to the current script").Should().BeTrue();
    });

    [TestMethod]
    public Task ReplyImitatingADiff_Always_IsNotDrawnAsOne() => Ui.RunAsync(async () =>
    {
        using var harness = PanelHarness.With(FakeChatClient.Text("```diff\n- var x = 1;\n+ var x = 2;\n```"));

        await harness.AskAsync("Set x to 2");

        harness.Panel.All<DiffView>().Should().BeEmpty();
        harness.Accept.IsEffectivelyEnabled.Should().BeFalse();
    });

    [TestMethod]
    public Task DiffColours_WithOddCharactersInTheScript_StayBesideTheirOwnLines() => Ui.RunAsync(() =>
    {
        var diff = new DiffView
        {
            Lines =
            [
                new ScriptDiffLine(ScriptDiffLineKind.Unchanged, "a\vb"),
                new ScriptDiffLine(ScriptDiffLineKind.Unchanged, "日本語 🙂 ẤẦ"),
                new ScriptDiffLine(ScriptDiffLineKind.Unchanged, ""),
                new ScriptDiffLine(ScriptDiffLineKind.Added, "last"),
            ],
        };
        var window = Ui.Show(diff);

        var text = diff.Find<SelectableTextBlock>("_text");
        var stripe = diff.All<Border>().Single(b => b.Classes.Contains("added"));
        var line = text.TextLayout.HitTestTextPosition(diff.DiffText.IndexOf("last", StringComparison.Ordinal));

        window.PointIn(text, 0, line.Center.Y).Y.Should().BeApproximately(
            window.PointIn(stripe, 0, stripe.Bounds.Height / 2).Y, 2);
        window.Close();
        return Task.CompletedTask;
    });
}
