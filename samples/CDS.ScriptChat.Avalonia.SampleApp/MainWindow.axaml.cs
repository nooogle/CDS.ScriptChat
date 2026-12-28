using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using CDS.CSharpScript2;

namespace CDS.ScriptChat.SampleApp;

/// <summary>
/// An ordinary Avalonia app that happens to have a C# script editor, showing what adopting
/// CDS.ScriptChat costs on Windows and macOS.
/// </summary>
/// <remarks>
/// <para>
/// The whole integration is <see cref="InitializeChat"/> — two calls — and one element in the
/// XAML. Everything else here is the app's own business: running the script and showing its output.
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
    /// The entire integration: tell the panel how to read and write the script, and which type
    /// describes what a script can reach.
    /// </summary>
    /// <remarks>
    /// <c>api: typeof(ScriptGlobals)</c> does two jobs. It generates the list of what exists for the
    /// system prompt, and it answers <c>lookup_symbol</c> with real signatures and documentation. The
    /// prose above that list comes from <c>scriptchat.context.md</c>, beside the executable.
    /// </remarks>
    private void InitializeChat(string applicationName)
    {
        _chatPanel.AddScript(
            name: "Inspection",
            read: () => _scriptEditor.Script,
            write: script => _scriptEditor.Script = script,
            api: typeof(ScriptGlobals));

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

    private void ReportFromScript(string message) => Dispatcher.UIThread.Invoke(() => AppendOutput(message));

    private void AppendOutput(string message)
    {
        _outputTextBox.Text += message + Environment.NewLine;
        _outputTextBox.CaretIndex = _outputTextBox.Text.Length;
    }
}
