using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

using CDS.ScriptChat.Core;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// The control to put in an app (D23): a <see cref="ScriptChatPanel"/> with a selector above it
/// choosing which script the conversation is about, and buttons to start a new conversation and to
/// open the settings.
/// </summary>
/// <remarks>
/// <para>
/// There is one panel but N conversations — a <see cref="ScriptChatSession"/> per target, kept
/// alive independently. Switching target swaps which session the transcript renders and which
/// target's read/write delegates the inner panel points at, so each conversation keeps its own
/// history and switching back and forth loses nothing.
/// </para>
/// <para>
/// Only drawing and the settings window are handled here. Which conversation is showing, and the
/// client they all share, are <see cref="ScriptChatHostController"/>'s job (D28).
/// </para>
/// <para>
/// Creating one filters content out of Avalonia's log for the whole app. See
/// <see cref="AvaloniaLogFilter"/>.
/// </para>
/// </remarks>
public partial class ScriptChatHostPanel : UserControl, IDisposable
{
    private readonly ScriptChatHostController _controller;

    /// <summary>The settings window, while it is open.</summary>
    private ScriptChatSettingsWindow? _settingsWindow;

    // Runs before the first panel exists, so that nothing about one is logged unfiltered (D33).
    static ScriptChatHostPanel()
    {
        AvaloniaLogFilter.EnsureInstalled();
    }

    /// <summary>Initialises a new instance of the <see cref="ScriptChatHostPanel"/> class.</summary>
    public ScriptChatHostPanel()
    {
        AvaloniaLogFilter.EnsureInstalled();

        InitializeComponent();

        _controller = new ScriptChatHostController(_chatPanel.Controller);
        _controller.PropertyChanged += OnControllerPropertyChanged;
        _header.DataContext = _controller;
    }

    /// <summary>Raised when the user asks for the provider/key settings.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>
    /// Raised after an accepted edit has been written into an editor, so the host can report it.
    /// </summary>
    public event EventHandler<ScriptEditAcceptedEventArgs>? EditAccepted
    {
        add => _chatPanel.EditAccepted += value;
        remove => _chatPanel.EditAccepted -= value;
    }

    /// <summary>
    /// Gets or sets the factory the chat library logs through. Set it before
    /// <see cref="Configure"/> so the client and sessions it builds are instrumented too.
    /// </summary>
    public ILoggerFactory? LoggerFactory
    {
        get => _controller.LoggerFactory;
        set => _controller.LoggerFactory = value;
    }

    /// <summary>
    /// Gets or sets the callback that returns the image the host is showing, or
    /// <see langword="null"/> from it when there is none at the moment. Setting it adds an
    /// <b>Attach current image</b> button, whichever script is selected.
    /// </summary>
    /// <remarks>
    /// Called only when the user presses that button. The image is then shown beside the input box
    /// and is not sent until the user sends a message.
    /// </remarks>
    public Func<ScriptChatImage?>? HostImageProvider
    {
        get => _chatPanel.HostImageProvider;
        set => _chatPanel.HostImageProvider = value;
    }

    /// <summary>
    /// Gets where API keys are kept, once <see cref="UseStoredKey(string)"/> has been called.
    /// <see langword="null"/> when the host manages keys itself.
    /// </summary>
    public IApiKeyStore? ApiKeyStore => _controller.ApiKeyStore;

    /// <summary>
    /// Gets what holds keys where there is no built-in store. Kept with the panel, so that calling
    /// <see cref="UseStoredKey(string)"/> again does not lose them.
    /// </summary>
    internal SessionApiKeyStore SessionKeyStore { get; } = new();

    /// <summary>
    /// Takes over the whole API-key story: loads the user's stored key on startup, opens the
    /// settings window when they ask for it, and remembers the provider and model they choose.
    /// </summary>
    /// <param name="applicationName">
    /// The host application's name, used to keep its keys and preferences separate from other
    /// apps that embed this panel.
    /// </param>
    /// <remarks>
    /// <para>
    /// On Windows the key is encrypted for the current user by <see cref="DpapiApiKeyStore"/>, and
    /// on macOS it is in the user's keychain, through <see cref="KeychainApiKeyStore"/>. On other
    /// platforms there is no built-in store, so it is kept in memory by this panel and lost with it,
    /// and the settings say so. To keep it for longer, use the overload that takes an
    /// <see cref="IApiKeyStore"/>.
    /// </para>
    /// <para>
    /// On macOS this call can block while the user is asked to let the app read its key, which
    /// mostly happens after an app without a stable code signature has changed.
    /// </para>
    /// <para>
    /// It can be called before or after the scripts are added. Bring your own key: nothing ships
    /// with the app, and the panel stays switched off with a pointer at the settings until the user
    /// supplies one (D3).
    /// </para>
    /// <para>
    /// The provider and model are remembered in a small file in the user's application data. A
    /// host that would rather keep them in its own settings uses an overload that takes a
    /// load/save pair.
    /// </para>
    /// <para>
    /// The settings window opens as well as <see cref="SettingsRequested"/> being raised. A host
    /// that wants a different settings experience should not call this.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    public void UseStoredKey(string applicationName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);

        UseStoredKey(CreateDefaultKeyStore(applicationName), applicationName);
    }

    /// <summary>
    /// Takes over the API-key story over a key store the host supplies, remembering the provider
    /// and model as <see cref="UseStoredKey(string)"/> does.
    /// </summary>
    /// <param name="keyStore">Where API keys are kept between sessions.</param>
    /// <param name="applicationName">
    /// The host application's name, used to keep its preferences separate from other apps that
    /// embed this panel.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="keyStore"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    public void UseStoredKey(IApiKeyStore keyStore, string applicationName)
    {
        ArgumentNullException.ThrowIfNull(keyStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);

        ShowOwnSettingsWhenRequested();
        _controller.UseStoredKey(keyStore, applicationName);
    }

    /// <summary>
    /// Takes over the API-key story, but leaves the host to persist which provider and model the
    /// user chose — for an app that already has a settings file of its own.
    /// </summary>
    /// <param name="applicationName">
    /// The host application's name, scoping the key store where there is a built-in one.
    /// </param>
    /// <param name="loadPreference">
    /// Returns the provider and model last applied, or <see langword="null"/> for none — in which
    /// case the panel starts on <see cref="ScriptChatProvider.Claude"/>.
    /// </param>
    /// <param name="savePreference">
    /// Records the provider and model each time the user applies a configuration. Never receives
    /// the API key.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException">Either delegate is <see langword="null"/>.</exception>
    public void UseStoredKey(
        string applicationName,
        Func<ScriptChatProviderPreference?> loadPreference,
        Action<ScriptChatProviderPreference> savePreference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);

        UseStoredKey(CreateDefaultKeyStore(applicationName), loadPreference, savePreference);
    }

    /// <summary>
    /// Takes over the API-key story over a key store the host supplies, and leaves the host to
    /// persist which provider and model the user chose.
    /// </summary>
    /// <param name="keyStore">Where API keys are kept between sessions.</param>
    /// <param name="loadPreference">
    /// Returns the provider and model last applied, or <see langword="null"/> for none — in which
    /// case the panel starts on <see cref="ScriptChatProvider.Claude"/>.
    /// </param>
    /// <param name="savePreference">
    /// Records the provider and model each time the user applies a configuration. Never receives
    /// the API key.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public void UseStoredKey(
        IApiKeyStore keyStore,
        Func<ScriptChatProviderPreference?> loadPreference,
        Action<ScriptChatProviderPreference> savePreference)
    {
        ArgumentNullException.ThrowIfNull(keyStore);
        ArgumentNullException.ThrowIfNull(loadPreference);
        ArgumentNullException.ThrowIfNull(savePreference);

        ShowOwnSettingsWhenRequested();
        _controller.UseStoredKey(keyStore, loadPreference, savePreference);
    }

    /// <summary>
    /// Tells the panel which scripts it can talk about, replacing any already added.
    /// </summary>
    /// <remarks>
    /// The lower-level counterpart of <see cref="AddScript(string, Func{string}, Action{string}, Type, Type[])"/>,
    /// for a host that builds its own <see cref="ScriptChatTarget"/> list. Order does not matter:
    /// calling this after the panel is already configured gives every target a conversation
    /// straight away.
    /// </remarks>
    /// <param name="targets">The targets to offer, in the order they appear in the selector.</param>
    /// <exception cref="ArgumentNullException"><paramref name="targets"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="targets"/> is empty.</exception>
    public void SetTargets(params ScriptChatTarget[] targets) => _controller.SetTargets(targets);

    /// <summary>
    /// Adds one script for the assistant to talk about, wiring its symbol lookup and orientation
    /// from the host's own API types. This is the easy path; call it once per script.
    /// </summary>
    /// <param name="name">The label shown on the target selector, e.g. <c>"Processing"</c>.</param>
    /// <param name="read">Reads the script currently in the host's editor.</param>
    /// <param name="write">Replaces the script, once the user has accepted an edit (D5).</param>
    /// <param name="api">
    /// The globals type the script is compiled against, or — for a host with no globals
    /// indirection — its API class. Drives <em>both</em> the orientation index and
    /// <c>lookup_symbol</c>, so what the model is told exists and what it can then ask about
    /// cannot drift apart.
    /// </param>
    /// <param name="additionalTypes">
    /// Types the script works with that <paramref name="api"/> does not itself expose — typically
    /// the panel and component types its properties hand results out through.
    /// </param>
    /// <remarks>
    /// <para>
    /// The orientation blurb is the host's own prose followed by an index generated from
    /// <paramref name="api"/> by reflection, so the list of what exists cannot fall behind the
    /// code. The prose comes from <c>scriptchat.&lt;name&gt;.context.md</c> beside the
    /// executable if that file is deployed, falling back to a shared
    /// <c>scriptchat.context.md</c> — so a host with several scripts writes one file until a
    /// script actually needs its own.
    /// </para>
    /// <para>
    /// Symbol lookup resolves against a metadata-only compilation over the host's own assemblies,
    /// built lazily on the first lookup rather than here, so wiring the panel up costs nothing at
    /// startup. A host whose editor produces a real <see cref="Microsoft.CodeAnalysis.Compilation"/>
    /// should use the overload taking a session-options factory and supply
    /// <see cref="RoslynSymbolLookupProvider"/> over that instead — it reflects what the script
    /// can currently see, which a metadata compilation cannot.
    /// </para>
    /// <para>
    /// Order does not matter: calling this after the panel is already configured gives the new
    /// script a conversation straight away.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException">Any other argument is <see langword="null"/>.</exception>
    public void AddScript(
        string name,
        Func<string> read,
        Action<string> write,
        Type api,
        params Type[] additionalTypes)
    {
        _controller.AddScript(name, read, write, api, additionalTypes);
    }

    /// <summary>
    /// Adds one script, with the host deciding for itself what each new conversation about it is
    /// given — its own symbol engine, or an orientation blurb built per conversation.
    /// </summary>
    /// <param name="name">The label shown on the target selector.</param>
    /// <param name="read">Reads the script currently in the host's editor.</param>
    /// <param name="write">Replaces the script, once the user has accepted an edit (D5).</param>
    /// <param name="createSessionOptions">
    /// Builds the options for a new conversation about this script. A factory rather than a fixed
    /// value so a host can capture something that is only true when the conversation starts — a
    /// snapshot of a counterpart script, say.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException">Any other argument is <see langword="null"/>.</exception>
    public void AddScript(
        string name,
        Func<string> read,
        Action<string> write,
        Func<ScriptChatSessionOptions> createSessionOptions)
    {
        _controller.AddScript(name, read, write, createSessionOptions);
    }

    /// <summary>
    /// Builds a chat client from a provider configuration and starts a fresh conversation for
    /// every target. This is what an applied settings change, and the startup restore of a
    /// stored key, both feed into.
    /// </summary>
    /// <param name="clientOptions">The provider, key, and model to use.</param>
    /// <remarks>
    /// A configuration that cannot produce a client leaves the panel switched off with the reason
    /// shown, rather than throwing at the caller — the same behaviour the library's own
    /// <c>Configure</c> has.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void Configure(ScriptChatClientOptions clientOptions) => _controller.Configure(clientOptions);

    /// <summary>
    /// Restarts every target's conversation from scratch. Call this whenever the open document
    /// changes — a different document loaded, or a new one created — since an existing session's
    /// counterpart-script snapshot, and its whole history, belong to whichever document was open
    /// when it started.
    /// </summary>
    public void RestartConversations() => _controller.RestartConversations();

    /// <summary>
    /// Switches the feature off, showing why. Used when no API key is configured, so the panel
    /// reads as unconfigured rather than broken.
    /// </summary>
    /// <param name="reason">A short explanation to show the user.</param>
    public void SetUnavailable(string reason) => _controller.SetUnavailable(reason);

    /// <summary>
    /// Closes the settings if they are open, disposes the chat client, and disconnects the panel
    /// from its conversations.
    /// </summary>
    /// <remarks>
    /// Call it when the panel is finished with. Leaving the visual tree does not do it, because
    /// that also happens when the panel's tab is switched away from or its pane is docked elsewhere.
    /// </remarks>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases what the panel owns.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        _settingsWindow?.Close();
        _controller.PropertyChanged -= OnControllerPropertyChanged;
        _header.DataContext = null;
        _header.IsEnabled = false;

        // The chat panel first, so that a turn failing because its client has gone is not shown.
        _chatPanel.Dispose();
        _controller.Dispose();
        SessionKeyStore.ClearAll();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();
        base.OnAttachedToVisualTree(e);
    }

    private IApiKeyStore CreateDefaultKeyStore(string applicationName)
    {
        if (OperatingSystem.IsWindows())
        {
            return DpapiApiKeyStore.ForApplication(applicationName, LoggerFactory?.CreateLogger(typeof(DpapiApiKeyStore)));
        }

        return OperatingSystem.IsMacOS()
            ? KeychainApiKeyStore.ForApplication(applicationName, LoggerFactory?.CreateLogger(typeof(KeychainApiKeyStore)))
            : SessionKeyStore;
    }

    private void ShowOwnSettingsWhenRequested()
    {
        // Called before the stored key is loaded, so that if a host's store or delegate throws the
        // user can still open the settings and recover.
        //
        // Unsubscribed first so calling UseStoredKey twice does not handle one click twice.
        SettingsRequested -= OnStoredKeySettingsRequested;
        SettingsRequested += OnStoredKeySettingsRequested;
    }

    private void OnStoredKeySettingsRequested(object? sender, EventArgs e)
    {
        // Possible when the window could not be made modal, or while it is on its way out.
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new ScriptChatSettingsWindow();

        // The host may have given just this part of its window a theme of its own.
        var theme = window.Bind(
            ThemeVariantScope.RequestedThemeVariantProperty,
            this.GetObservable(ThemeVariantScope.ActualThemeVariantProperty));

        var settings = window.Settings;
        settings.LoggerFactory = LoggerFactory;
        settings.ConfigurationApplied += (_, applied) => _controller.ApplyConfiguration(applied.ClientOptions);
        window.Closed += (_, _) =>
        {
            theme.Dispose();
            _settingsWindow = null;
        };

        if (_controller.CurrentPreference is { } preference)
        {
            settings.ShowApplied(preference);
        }

        // Last, so that the store is asked only for the key of the provider being shown, and with
        // logging already in place.
        settings.KeyStore = ApiKeyStore;

        _settingsWindow = window;
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            _ = window.ShowDialog(owner);
        }
        else
        {
            window.Show();
        }
    }

    private void OnControllerPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        AvaloniaLogFilter.EnsureInstalled();

    private void OnNewConversationButtonClick(object? sender, RoutedEventArgs e) => _controller.StartNewConversation();

    private void OnSettingsButtonClick(object? sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
}
