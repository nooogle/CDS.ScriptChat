using Avalonia.Controls;
using Avalonia.Media.Imaging;

using AwesomeAssertions;

using CDS.CSharpScript2.AvaloniaEditor;
using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;
using CDS.ScriptChat.SampleApp;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// The acceptance test for the Avalonia package (milestone 5): the sample answers a question, takes
/// one edit, refuses another, and runs the result in a real script editor.
/// </summary>
[TestClass]
[TestCategory("SampleApp")]
public sealed class SampleAppTests
{
    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task WholeLoop_AskAcceptRejectRun(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);
        var editor = Editor(window);
        var original = editor.Script;
        var client = new FakeChatClient(
        [
            FakeChatClient.Text("It checks each part against the tolerance."),
            .. PanelHarness.ProposeEdit("API.Log(\"accepted\");", "Log a line", "Here is an edit."),
            .. PanelHarness.ProposeEdit("API.Log(\"rejected\");", "Log another", "Here is another."),
        ]);
        Chat(window).AttachSession(new ScriptChatSession(client));

        await AskAsync(window, "What does this do?");
        window.Shows("It checks each part against the tolerance.").Should().BeTrue();
        string.Concat(client.ReceivedRequests[0].Select(m => m.Text)).Should().Contain("API.Measure(part)", "the model has to see the script");

        await AskAsync(window, "Log a line instead");
        editor.Script.Should().Be(original, "nothing changes until the user accepts");
        window.Click(window.Find<Button>("_acceptButton"));
        editor.Script.Should().Be("API.Log(\"accepted\");");

        await AskAsync(window, "And another");
        window.Click(window.Find<Button>("_rejectButton"));
        editor.Script.Should().Be("API.Log(\"accepted\");");

        (await RunAsync(window)).Should().Be("accepted" + Environment.NewLine);
        window.Close();
    });

    [TestMethod]
    public Task DefaultScript_Runs() => Ui.RunAsync(async () =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);

        (await RunAsync(window)).Should().EndWith("2 passed, 2 failed." + Environment.NewLine);

        window.Close();
    });

    [TestMethod]
    [DataRow("API.Nonsense();", "The script did not compile:", "Nonsense")]
    [DataRow("API.Measure(\"Z-1\");", "The script failed:", "No part called 'Z-1'")]
    public Task ScriptWithAMistake_SaysSoAndCanBeRunAgain(string script, string heading, string detail) => Ui.RunAsync(async () =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);
        Editor(window).Script = script;

        (await RunAsync(window)).Should().StartWith(heading).And.Contain(detail);

        Editor(window).Script = "API.Log(\"fixed\");";
        (await RunAsync(window)).Should().Be("fixed" + Environment.NewLine);
        window.Close();
    });

    [TestMethod]
    public Task ScriptThatLogsALot_KeepsTheEndOfItsOutput() => Ui.RunAsync(async () =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);
        Editor(window).Script = "for (var i = 0; i < 200_000; i++) API.Log(i.ToString());";

        var output = await RunAsync(window);

        output.Should().EndWith("199998" + Environment.NewLine + "199999" + Environment.NewLine);
        output!.Length.Should().BeLessThanOrEqualTo(20_000);
        window.Close();
    });

    [TestMethod]
    public Task CurrentImage_Attached_IsThePictureOfTheFixture() => Ui.RunAsync(async () =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);
        var client = new FakeChatClient(FakeChatClient.Text("Two parts are red."));
        Chat(window).AttachSession(new ScriptChatSession(client));
        Ui.Settle();

        window.Click(window.Find<Button>("_attachHostImageButton"));
        await AskAsync(window, "Which parts look wrong?");

        var sent = client.ReceivedRequests.Single()[^1].Contents.OfType<DataContent>().Should().ContainSingle().Which;
        sent.MediaType.Should().Be("image/png");
        client.ReceivedRequests.Single()[^1].Contents.OfType<TextContent>().First().Text
            .Should().Contain("The parts on the fixture");
        using var picture = new Bitmap(new MemoryStream(sent.Data.ToArray()));
        picture.PixelSize.Width.Should().BeGreaterThan(400);
        window.Close();
    });

    [TestMethod]
    public Task WithNoKey_ChatIsOffAndSaysWhatToDo() => Ui.RunAsync(() =>
    {
        using var app = new KeychainTestApp();
        var window = Show(app);

        window.Shows("No API key yet. Choose Settings… to enter your own.").Should().BeTrue();

        window.Close();
        return Task.CompletedTask;
    });

    /// <summary>What the two calls give the model, from this build's own assembly and files.</summary>
    [TestMethod]
    public async Task Model_IsToldTheApiItsDocumentationAndTheHostsProse()
    {
        var options = ScriptChatSessionOptions.ForHostApi(typeof(ScriptGlobals));
        var record = await options.SymbolLookup.LookupAsync("Record", "API");

        options.OrientationBlurb.Should().Contain("widget inspection station").And.Contain("- `API`:").And.Contain("Measure");
        record!.Signature.Should().Contain("InspectionApi.Record(string partName, bool passed)");
        record.XmlDocSummary.Should().Be("Records a pass or fail verdict against a part, and reports it to the operator.");
    }

    private static MainWindow Show(KeychainTestApp app)
    {
        var window = new MainWindow(app.Name);
        window.Show();
        Ui.Settle();
        return window;
    }

    private static AvaloniaScriptEditor Editor(Window window) => window.Find<AvaloniaScriptEditor>("_scriptEditor");

    private static ScriptChatPanel Chat(Window window) => window.All<ScriptChatPanel>().Single();

    private static async Task AskAsync(Window window, string prompt)
    {
        Chat(window).Controller.InputText = prompt;
        window.Click(window.Find<Button>("_sendButton"));
        await Ui.WaitUntilAsync(() => !Chat(window).Controller.IsSending);
    }

    private static async Task<string?> RunAsync(Window window)
    {
        var button = window.Find<Button>("_runButton");
        window.Click(button);
        await Ui.WaitUntilAsync(() => button.IsEnabled);
        return window.Find<TextBox>("_outputTextBox").Text;
    }
}
