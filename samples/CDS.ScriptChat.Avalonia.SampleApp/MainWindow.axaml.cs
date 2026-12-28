using System.Text;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using CDS.CSharpScript2;
using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.SampleApp;

/// <summary>
/// An ordinary Avalonia app that happens to have a C# script editor, showing what adopting
/// CDS.ScriptChat costs on Windows and macOS.
/// </summary>
/// <remarks>
/// <para>
/// The whole integration is <see cref="InitializeChat"/> — two calls and an optional image — and one element in
/// the XAML. Everything else here is the app's own business: running the script and showing its output.
/// </para>
/// <para>
/// Bring your own key. Nothing ships with this sample; the chat stays switched off until you enter
/// one with its Settings button (D3).
/// </para>
/// </remarks>
public partial class MainWindow : Window
{
    /// <summary>
    /// Scopes the stored key and the remembered provider. The WinForms sample uses the same name, so
    /// on Windows each finds a key entered in the other.
    /// </summary>
    internal const string ApplicationName = "CDS.ScriptChat.SampleApp";

    private const string DefaultScript = """
        // Check every part on the fixture against the job's tolerance.
        foreach (var part in API.Parts)
        {
            var reading = API.Measure(part);
            API.Record(part, reading >= LowerLimitMm && reading <= UpperLimitMm);
        }

        API.Log($"{API.PassCount} passed, {API.FailCount} failed.");
        """;

    /// <summary>Only the most recent output is kept, because a text box slows down as its text grows.</summary>
    private const int MaxOutputLength = 20_000;

    /// <summary>What the script has logged and the window has not shown yet. Lock it before use.</summary>
    private readonly StringBuilder _pendingOutput = new();

    /// <summary>Initialises a new instance of the <see cref="MainWindow"/> class, for the XAML previewer.</summary>
    public MainWindow()
    {
        InitializeComponent();
        InitializeEditor();
    }

    /// <summary>Initialises a new instance of the <see cref="MainWindow"/> class.</summary>
    /// <param name="applicationName">What to keep the user's key under.</param>
    public MainWindow(string applicationName)
        : this()
    {
        InitializeChat(applicationName);
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _chatPanel.Dispose();
        _scriptEditor.Dispose();
        base.OnClosed(e);
    }

    /// <summary>
    /// The entire integration: tell the panel how to read and write the script, which type
    /// describes what a script can reach, and what image the app is showing.
    /// </summary>
    /// <remarks>
    /// <c>api: typeof(ScriptGlobals)</c> does two jobs. It generates the list of what exists for the
    /// system prompt, and it answers <c>lookup_symbol</c> with real signatures and documentation. The
    /// prose above that list comes from <c>scriptchat.context.md</c>, beside the executable.
    /// <para>
    /// The image is optional. Offering one adds an <b>Attach current image</b> button, and it is
    /// drawn only when the user presses that.
    /// </para>
    /// </remarks>
    private void InitializeChat(string applicationName)
    {
        _chatPanel.AddScript(
            name: "Inspection",
            read: () => _scriptEditor.Script,
            write: script => _scriptEditor.Script = script,
            api: typeof(ScriptGlobals));

        _chatPanel.HostImageProvider = () => new ScriptChatImage(_fixtureView.ToPng(), "image/png")
        {
            Description = "The parts on the fixture, as this app draws them. It is a diagram and not a photo.",
        };

        _chatPanel.UseStoredKey(applicationName);
    }

    /// <summary>Nothing to do with the chat: this gives the editor completion and error checking.</summary>
    private void InitializeEditor()
    {
        _scriptEditor.Environment = ScriptEnvironment.Default
            .WithAdditionalNamespaceName("System.Linq")
            .WithAdditionalNamespaceName("System.Collections.Generic")
            .WithAdditionalReferenceForType(typeof(Enumerable))
            .WithGlobalType<ScriptGlobals>();
        _scriptEditor.Script = DefaultScript;
    }

    private async void OnRunButtonClick(object? sender, RoutedEventArgs e)
    {
        _runButton.IsEnabled = false;
        _outputTextBox.Clear();

        try
        {
            await RunScriptAsync().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            // The script is the user's own code: anything it throws ends here rather than taking the
            // app down.
            AppendOutput($"The script failed: {exception.Message}");
        }
        finally
        {
            ShowPendingOutput();
            _runButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// Runs the editor's contents against a fresh <see cref="ScriptGlobals"/>, so the sample shows
    /// the whole loop: ask, accept, run.
    /// </summary>
    private async Task RunScriptAsync()
    {
        var script = await _scriptEditor.CompileAsync().ConfigureAwait(true);
        if (script.HasErrors)
        {
            AppendOutput("The script did not compile:");
            foreach (var message in script.CompilationOutput.Messages)
            {
                AppendOutput($"  {message}");
            }

            return;
        }

        // Away from the UI thread, so that a slow script does not freeze the window.
        var globals = new ScriptGlobals { API = new InspectionApi(ReportFromScript) };
        await Task.Run(() => script.RunAsync<object?>(globals)).ConfigureAwait(true);
    }

    /// <summary>
    /// Called from the script's thread, which can log far faster than the window can draw. So lines
    /// are collected, and shown together when the window has nothing more urgent to do.
    /// </summary>
    private void ReportFromScript(string message)
    {
        lock (_pendingOutput)
        {
            var alreadyScheduled = _pendingOutput.Length > 0;
            _pendingOutput.AppendLine(message);

            if (_pendingOutput.Length > 2 * MaxOutputLength)
            {
                _pendingOutput.Remove(0, _pendingOutput.Length - MaxOutputLength);
            }

            if (alreadyScheduled)
            {
                return;
            }
        }

        Dispatcher.UIThread.Post(ShowPendingOutput, DispatcherPriority.Background);
    }

    private void ShowPendingOutput()
    {
        string pending;
        lock (_pendingOutput)
        {
            pending = _pendingOutput.ToString();
            _pendingOutput.Clear();
        }

        var output = _outputTextBox.Text + pending;
        _outputTextBox.Text = output.Length > MaxOutputLength ? output[^MaxOutputLength..] : output;
        _outputTextBox.CaretIndex = _outputTextBox.Text.Length;
    }

    /// <summary>Shows one of the app's own messages, after anything the script logged first.</summary>
    private void AppendOutput(string message)
    {
        ReportFromScript(message);
        ShowPendingOutput();
    }
}
