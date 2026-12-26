using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using Microsoft.Extensions.AI;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>A panel in a window, with a scripted model behind it and a string for an editor.</summary>
internal sealed class PanelHarness : IDisposable
{
    public const string OriginalScript = "var x = 1;\nvar y = 1;";

    private PanelHarness(IChatClient client, double height)
    {
        Session = new ScriptChatSession(client);
        Panel.ScriptTextProvider = () => Script;
        Panel.ScriptTextSetter = script => Script = script;
        Panel.AttachSession(Session);
        Window = Ui.Show(Panel, height: height);
    }

    public ScriptChatPanel Panel { get; } = new();

    public ScriptChatSession Session { get; }

    public Window Window { get; }

    public string Script { get; set; } = OriginalScript;

    public TextBox Input => Panel.Find<TextBox>("_inputTextBox");

    public Button Send => Panel.Find<Button>("_sendButton");

    public Button Accept => Panel.Find<Button>("_acceptButton");

    public Button Reject => Panel.Find<Button>("_rejectButton");

    public string Status => Panel.Find<TextBlock>("_statusText").Text ?? "";

    public ScrollViewer Scroller => Panel.Find<ScrollViewer>("_scroller");

    public IReadOnlyList<TranscriptEntryView> Entries => [.. Panel.All<TranscriptEntryView>()];

    public double DistanceFromEnd => Scroller.Extent.Height - Scroller.Viewport.Height - Scroller.Offset.Y;

    public static PanelHarness With(params ChatResponse[] replies) => new(new FakeChatClient(replies), 700);

    public static PanelHarness With(IChatClient client) => new(client, 700);

    public static PanelHarness WithReplies(int count) =>
        With([.. Enumerable.Range(0, count).Select(_ => FakeChatClient.Text("ok"))]);

    /// <summary>The two responses that make up one turn proposing a new script.</summary>
    public static ChatResponse[] ProposeEdit(
        string newScript = "var x = 2;\nvar y = 1;",
        string summary = "Bump x to 2",
        string text = "I have bumped x to 2.") =>
    [
        FakeChatClient.ToolCall("propose_script_edit", new Dictionary<string, object?>
        {
            ["newScript"] = newScript,
            ["summary"] = summary,
        }),
        FakeChatClient.Text(text),
    ];

    /// <summary>Types a prompt and presses Enter, then waits for the turn to end.</summary>
    public async Task AskAsync(string prompt)
    {
        Input.Focus();
        Window.KeyTextInput(prompt);
        Window.Press(global::Avalonia.Input.PhysicalKey.Enter);
        await Ui.WaitUntilAsync(() => !Panel.Controller.IsSending);
    }

    public void Dispose()
    {
        Window.Close();
        Panel.Dispose();
    }
}
