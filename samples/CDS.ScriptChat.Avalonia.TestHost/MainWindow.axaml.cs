using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.TestHost.Demo;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDS.ScriptChat.TestHost;

/// <summary>
/// A diagnostic host: a plain text box standing in for the editor, the chat and settings panels
/// used separately, a live view of every <c>lookup_symbol</c> call, and this run's CSV log.
/// </summary>
/// <remarks>
/// The sample app shows the easy way to use the library. This shows the parts underneath, for a host
/// that supplies its own <see cref="ISymbolLookupProvider"/> and lays out the panels itself.
/// </remarks>
public partial class MainWindow : Window
{
    private const string StarterScript = """
        // Kestrel script. 'frame' is supplied by the host; return a KestrelFrame.
        // Try asking the panel: "denoise this dark-field frame, then count the bright spots"
        var result = frame;
        return result;
        """;

    private readonly KestrelSymbolLookupProvider _symbolLookup = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger _logger;
    private readonly string? _logFilePath;
    private readonly DemoConversation _demo;
    private readonly ProviderChoiceFile? _choice;

    /// <summary>Initialises a new instance of the <see cref="MainWindow"/> class, for the XAML previewer.</summary>
    public MainWindow()
        : this(NullLoggerFactory.Instance, logFilePath: null, keyStore: null, DemoConversation.None, choice: null)
    {
    }

    /// <summary>Initialises a new instance of the <see cref="MainWindow"/> class.</summary>
    /// <param name="loggerFactory">The factory every part of the panels logs through.</param>
    /// <param name="logFilePath">The CSV file this run is writing, or <see langword="null"/> for none.</param>
    /// <param name="keyStore">
    /// Where API keys are kept, or <see langword="null"/> to keep one in memory only.
    /// </param>
    /// <param name="demo">The canned conversation to start with.</param>
    /// <param name="choice">Remembers the provider and model, or <see langword="null"/> not to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="loggerFactory"/> is <see langword="null"/>.</exception>
    internal MainWindow(
        ILoggerFactory loggerFactory,
        string? logFilePath,
        IApiKeyStore? keyStore,
        DemoConversation demo,
        ProviderChoiceFile? choice)
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);

        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<MainWindow>();
        _logFilePath = logFilePath;
        _demo = demo;
        _choice = choice;

        InitializeComponent();

        _scriptTextBox.Text = StarterScript;
        _symbolLookup.SymbolRequested += OnSymbolRequested;
        _logFileText.Text = logFilePath is null ? "Logging is off for this run." : $"Log: {logFilePath}";
        _logFileButton.IsEnabled = logFilePath is not null;

        // The two delegates are the whole editor contract (D15).
        _chatPanel.LoggerFactory = loggerFactory;
        _chatPanel.ScriptTextProvider = () => _scriptTextBox.Text ?? string.Empty;
        _chatPanel.ScriptTextSetter = script => _scriptTextBox.Text = script;
        _chatPanel.SetUnavailable("Enter your API key above, then choose Apply.");

        // The logger first, so that loading the stored key is logged too.
        _settingsPanel.LoggerFactory = loggerFactory;
        _settingsPanel.ConfigurationApplied += OnConfigurationApplied;

        // Before the key store, so that only the key for this provider is read.
        if (choice?.Load() is { } preference)
        {
            _settingsPanel.ShowApplied(preference);
        }

        _settingsPanel.KeyStore = keyStore;

        // A key saved by an earlier run is used straight away, as ScriptChatHostPanel would.
        if (_settingsPanel.HasApiKey)
        {
            ConfigureChat(_settingsPanel.BuildClientOptions());
        }

        _logger.LogInformation(
            "Test host started. LogFile={LogFile} StarterScriptLength={StarterScriptLength}",
            logFilePath ?? "(none)",
            StarterScript.Length);
    }

    /// <inheritdoc />
    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // No provider key is needed: the replies are canned.
        if (_demo == DemoConversation.Markdown)
        {
            _chatPanel.AttachSession(await MarkdownDemo.CreateSessionAsync(StarterScript).ConfigureAwait(true));
        }
        else if (_demo == DemoConversation.Patch)
        {
            _chatPanel.AttachSession(await PatchDemo.CreateSessionAsync(StarterScript).ConfigureAwait(true));
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _settingsPanel.Dispose();
        _chatPanel.Dispose();
        base.OnClosed(e);
    }

    private void OnConfigurationApplied(object? sender, ScriptChatConfigurationEventArgs e)
    {
        _choice?.Save(e.ClientOptions);
        ConfigureChat(e.ClientOptions);
    }

    private void ConfigureChat(ScriptChatClientOptions clientOptions)
    {
        // scriptchat.context.md, read from beside the executable (D12).
        var orientation = HostOrientationResolver.Resolve(
            hostContext: null,
            searchDirectory: Path.Combine(AppContext.BaseDirectory, "kestrel"),
            logger: _loggerFactory.CreateLogger(typeof(HostOrientationResolver)));

        _lookupListBox.Items.Clear();
        _chatPanel.Configure(
            clientOptions,
            new ScriptChatSessionOptions
            {
                SymbolLookup = _symbolLookup,
                OrientationBlurb = orientation,
            });
    }

    // Tool calls arrive on a background thread.
    private void OnSymbolRequested(object? sender, SymbolLookupEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        _lookupListBox.Items.Add(e.ToString());
        _lookupListBox.ScrollIntoView(_lookupListBox.ItemCount - 1);
    });

    private async void OnLogFileButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_logFilePath is null)
        {
            return;
        }

        var opened = false;
        try
        {
            // Whatever opens a .csv, usually a spreadsheet. Every row is flushed, so it is readable
            // while the app is still running.
            opened = await Launcher.LaunchFileInfoAsync(new FileInfo(_logFilePath)).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Opening the log file failed.");
        }

        if (!opened)
        {
            _logFileText.Text = $"Could not open {_logFilePath}";
        }
    }
}
