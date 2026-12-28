using System.ComponentModel;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Everything a multi-script host panel does apart from drawing it: which
/// <see cref="ScriptChatTarget"/> the conversation is about, one conversation per target, and the
/// stored API key. Each UI package puts a thin view over one of these (D28).
/// </summary>
/// <remarks>
/// <para>
/// There is one <see cref="ScriptChatController"/> but N conversations — a
/// <see cref="ScriptChatSession"/> per target, kept alive independently. Switching target swaps
/// which session is attached and which script it reads and writes, so switching back and forth
/// loses nothing.
/// </para>
/// <para>
/// Every target shares a single <see cref="IChatClient"/>, which this controller owns and
/// disposes. Call it from the UI thread only.
/// </para>
/// </remarks>
public sealed class ScriptChatHostController : INotifyPropertyChanged, IDisposable
{
    private TargetState[] _targets = [];
    private int _selectedTargetIndex = -1;
    private IChatClient? _chatClient;
    private ILoggerFactory? _loggerFactory;
    private Func<ScriptChatProviderPreference?>? _loadPreference;
    private Action<ScriptChatProviderPreference>? _savePreference;

    /// <summary>
    /// Why the feature is switched off, or <see langword="null"/> when it is configured. Held so
    /// that switching target re-shows the reason rather than silently reverting to "Not
    /// configured."
    /// </summary>
    private string? _unavailableReason;

    /// <summary>Initialises a new instance of the <see cref="ScriptChatHostController"/> class.</summary>
    /// <param name="chat">The controller behind the chat panel this drives. The caller keeps ownership.</param>
    /// <exception cref="ArgumentNullException"><paramref name="chat"/> is <see langword="null"/>.</exception>
    public ScriptChatHostController(ScriptChatController chat)
    {
        ArgumentNullException.ThrowIfNull(chat);
        Chat = chat;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the controller that runs whichever conversation is selected.</summary>
    public ScriptChatController Chat { get; }

    /// <summary>Gets the scripts on offer, in selector order.</summary>
    public IReadOnlyList<ScriptChatTarget> Targets { get; private set; } = [];

    /// <summary>
    /// Gets or sets which of <see cref="Targets"/> the conversation is about, or -1 when there are
    /// none.
    /// </summary>
    /// <remarks>
    /// Setting an index that identifies no target is ignored, because a selector bound to this
    /// reports -1 while its items are being replaced.
    /// </remarks>
    public int SelectedTargetIndex
    {
        get => _selectedTargetIndex;
        set
        {
            if (value == _selectedTargetIndex || value < 0 || value >= _targets.Length)
            {
                return;
            }

            _selectedTargetIndex = value;
            OnPropertyChanged(nameof(SelectedTargetIndex));
            ShowSelectedTarget();
        }
    }

    /// <summary>Gets a value indicating whether the selected target has a conversation to replace.</summary>
    public bool CanStartNewConversation => SelectedState?.Session is not null;

    /// <summary>
    /// Gets where API keys are kept, once
    /// <see cref="UseStoredKey(IApiKeyStore, string)"/> has been called; otherwise
    /// <see langword="null"/>.
    /// </summary>
    public IApiKeyStore? ApiKeyStore { get; private set; }

    /// <summary>
    /// Gets the provider and model last configured or remembered, for the settings to open on, or
    /// <see langword="null"/> if there has been neither.
    /// </summary>
    public ScriptChatProviderPreference? CurrentPreference { get; private set; }

    /// <summary>
    /// Gets or sets the factory everything logs through, <see cref="Chat"/> included. Set it
    /// before <see cref="Configure"/> so the client and sessions it builds are instrumented too.
    /// </summary>
    public ILoggerFactory? LoggerFactory
    {
        get => _loggerFactory;
        set
        {
            _loggerFactory = value;
            Chat.LoggerFactory = value;
        }
    }

    private TargetState? SelectedState => _selectedTargetIndex < 0 ? null : _targets[_selectedTargetIndex];

    /// <summary>
    /// Uses the key stored for the provider the user last chose, remembering that choice in a
    /// small file beside the default key store.
    /// </summary>
    /// <param name="keyStore">Where API keys are kept between sessions.</param>
    /// <param name="applicationName">
    /// The host application's name, keeping its preference separate from other apps that embed
    /// this library.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="keyStore"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    public void UseStoredKey(IApiKeyStore keyStore, string applicationName)
    {
        var file = ProviderPreferenceFile.ForApplication(applicationName);
        UseStoredKey(keyStore, file.Load, file.Save);
    }

    /// <summary>
    /// Uses the key stored for the provider the user last chose, leaving the host to remember that
    /// choice — for an app that already has a settings file of its own.
    /// </summary>
    /// <param name="keyStore">Where API keys are kept between sessions.</param>
    /// <param name="loadPreference">
    /// Returns the provider and model last applied, or <see langword="null"/> for none — in which
    /// case <see cref="ScriptChatProvider.Claude"/> is used.
    /// </param>
    /// <param name="savePreference">
    /// Records the provider and model each time <see cref="ApplyConfiguration"/> is called. Never
    /// receives the API key.
    /// </param>
    /// <remarks>
    /// Can be called before or after the scripts are added. With no key stored, or one that cannot
    /// be read, the chat stays switched off with a pointer at the settings until the user supplies
    /// one (D3). It does not throw when the store or <paramref name="loadPreference"/> does.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public void UseStoredKey(
        IApiKeyStore keyStore,
        Func<ScriptChatProviderPreference?> loadPreference,
        Action<ScriptChatProviderPreference> savePreference)
    {
        ArgumentNullException.ThrowIfNull(keyStore);
        ArgumentNullException.ThrowIfNull(loadPreference);
        ArgumentNullException.ThrowIfNull(savePreference);

        _loadPreference = loadPreference;
        _savePreference = savePreference;
        ApiKeyStore = keyStore;

        RestoreStoredConfiguration();
    }

    /// <summary>
    /// Takes on a configuration the user has just applied in the settings: remembers the provider
    /// and model, then configures with it.
    /// </summary>
    /// <param name="clientOptions">What the user applied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void ApplyConfiguration(ScriptChatClientOptions clientOptions)
    {
        ArgumentNullException.ThrowIfNull(clientOptions);

        // Provider and model only. The key stays in the store the settings wrote it to, and
        // never passes through the preference delegates (D3).
        try
        {
            _savePreference?.Invoke(new ScriptChatProviderPreference(clientOptions.Provider, clientOptions.ModelId));
        }
        catch (Exception ex)
        {
            // The host's own code. The settings have already said the choice was applied, and not
            // remembering it for next time is no reason not to use it now.
            _loggerFactory?.CreateLogger(typeof(ScriptChatHostController)).PreferenceNotSaved(ex.GetType().Name, ex.HResult);
        }

        Configure(clientOptions);
    }

    /// <summary>
    /// Replaces the scripts that can be talked about, giving each a conversation straight away if
    /// a provider is already configured.
    /// </summary>
    /// <param name="targets">The targets to offer, in the order they appear in the selector.</param>
    /// <exception cref="ArgumentNullException"><paramref name="targets"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="targets"/> is empty.</exception>
    public void SetTargets(params ScriptChatTarget[] targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Length == 0)
        {
            throw new ArgumentException("At least one target is required.", nameof(targets));
        }

        ReplaceTargets([.. targets.Select(CreateState)], selectedIndex: 0);
    }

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
        // Checked here as well as in the overload below, so a blank name is reported against
        // this method's own parameter rather than surfacing from the orientation lookup.
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(additionalTypes);

        // Built once, not per conversation: the orientation and the reachable API are fixed for
        // the lifetime of the host, and rebuilding would discard the deferred compilation.
        var options = ScriptChatSessionOptions.ForHostApi(api, name, _loggerFactory, additionalTypes);

        AddScript(name, read, write, () => options);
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
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(createSessionOptions);

        // A script added after a provider is configured gets a conversation immediately, so a
        // host is free to call AddScript and UseStoredKey in either order.
        var state = CreateState(new ScriptChatTarget
        {
            DisplayName = name,
            ScriptTextProvider = read,
            ScriptTextSetter = write,
            CreateSessionOptions = createSessionOptions,
        });

        ReplaceTargets([.. _targets, state], Math.Max(_selectedTargetIndex, 0));
    }

    /// <summary>
    /// Builds a chat client from a provider configuration and starts a fresh conversation for
    /// every target.
    /// </summary>
    /// <param name="clientOptions">The provider, key, and model to use.</param>
    /// <remarks>
    /// A configuration that cannot produce a client leaves the chat switched off with the reason
    /// shown, rather than throwing at the caller.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void Configure(ScriptChatClientOptions clientOptions)
    {
        ArgumentNullException.ThrowIfNull(clientOptions);

        CurrentPreference = new ScriptChatProviderPreference(clientOptions.Provider, clientOptions.ModelId);

        IChatClient client;
        try
        {
            client = ScriptChatClientFactory.Create(clientOptions, _loggerFactory);
        }
        catch (Exception exception)
        {
            SetUnavailable($"That configuration could not be used: {exception.Message}");
            return;
        }

        // Only replace the client once the new one is in hand.
        var previous = _chatClient;
        _chatClient = client;
        previous?.Dispose();

        // The client is built here, so Chat.Configure — which is what normally puts the provider
        // on the status line — never runs.
        Chat.ReadyStatus = ScriptChatController.DescribeReady(clientOptions);

        _unavailableReason = null;
        RestartConversations();
    }

    /// <summary>
    /// Restarts every target's conversation from scratch. Call this whenever the open document
    /// changes — a different document loaded, or a new one created — since an existing session's
    /// counterpart-script snapshot, and its whole history, belong to whichever document was open
    /// when it started.
    /// </summary>
    public void RestartConversations()
    {
        if (_chatClient is null)
        {
            return;
        }

        foreach (var state in _targets)
        {
            state.Session = CreateSession(state.Target);
        }

        ShowSelectedTarget();
    }

    /// <summary>
    /// Discards the selected target's conversation and starts another. Also the way to refresh
    /// the context a session was built with, which is captured when the session is created.
    /// </summary>
    public void StartNewConversation()
    {
        if (_chatClient is null || SelectedState is not { } state)
        {
            return;
        }

        state.Session = CreateSession(state.Target);
        ShowSelectedTarget();
    }

    /// <summary>
    /// Switches the feature off, showing why. Used when no API key is configured, so the panel
    /// reads as unconfigured rather than broken.
    /// </summary>
    /// <param name="reason">A short explanation to show the user.</param>
    public void SetUnavailable(string reason)
    {
        _unavailableReason = reason;
        foreach (var state in _targets)
        {
            state.Session = null;
        }

        var previous = _chatClient;
        _chatClient = null;
        previous?.Dispose();

        ShowSelectedTarget();
    }

    /// <summary>Disposes the chat client, if one was built. <see cref="Chat"/> belongs to the caller.</summary>
    public void Dispose()
    {
        _chatClient?.Dispose();
        _chatClient = null;
    }

    /// <summary>
    /// Configures from the stored key for the remembered provider, or switches the feature off
    /// with a pointer at the settings when there is no usable key.
    /// </summary>
    private void RestoreStoredConfiguration()
    {
        if (ApiKeyStore is null)
        {
            return;
        }

        var preference = LoadPreference() ?? new ScriptChatProviderPreference(ScriptChatProvider.Claude, null);

        // Before the key is looked for: without one, the settings should still open on this.
        CurrentPreference = preference;

        string? apiKey;
        try
        {
            apiKey = ApiKeyStore.Load(preference.Provider);
        }
        catch (Exception exception)
        {
            // Any exception, because the store can be the host's own and this runs as the app
            // starts. By type and code alone, because a message could quote the key (D34).
            _loggerFactory?.CreateLogger(typeof(ScriptChatHostController))
                .ApiKeyStoreFailed("read", preference.Provider, exception.GetType().Name, exception.HResult);

            // Said out loud, because prompting for a key the user believes they already entered
            // is baffling.
            SetUnavailable("The stored API key could not be read. Choose Settings… to enter it again.");
            return;
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            SetUnavailable("No API key yet. Choose Settings… to enter your own.");
            return;
        }

        Configure(new ScriptChatClientOptions
        {
            Provider = preference.Provider,
            ApiKey = apiKey,
            ModelId = string.IsNullOrWhiteSpace(preference.ModelId)
                ? ScriptChatModels.DefaultForProvider(preference.Provider)
                : preference.ModelId,
        });
    }

    /// <summary>
    /// Gets the remembered provider and model, or <see langword="null"/> when there is none that
    /// can be used, such as one saved by a newer version.
    /// </summary>
    private ScriptChatProviderPreference? LoadPreference()
    {
        try
        {
            return _loadPreference?.Invoke() is { } preference && Enum.IsDefined(preference.Provider) ? preference : null;
        }
        catch (Exception exception)
        {
            _loggerFactory?.CreateLogger(typeof(ScriptChatHostController))
                .PreferenceNotLoaded(exception.GetType().Name, exception.HResult);
            return null;
        }
    }

    private void ReplaceTargets(TargetState[] targets, int selectedIndex)
    {
        _targets = targets;
        _selectedTargetIndex = selectedIndex;
        Targets = [.. targets.Select(state => state.Target)];

        // In this order, so a selector has its new items before it is told which one to show.
        OnPropertyChanged(nameof(Targets));
        OnPropertyChanged(nameof(SelectedTargetIndex));

        ShowSelectedTarget();
    }

    private TargetState CreateState(ScriptChatTarget target) => new(target) { Session = CreateSession(target) };

    private ScriptChatSession? CreateSession(ScriptChatTarget target)
    {
        if (_chatClient is null)
        {
            return null;
        }

        var options = target.CreateSessionOptions();
        return new ScriptChatSession(_chatClient, options with { LoggerFactory = options.LoggerFactory ?? _loggerFactory });
    }

    /// <summary>Points <see cref="Chat"/> at the selected target's script and conversation.</summary>
    private void ShowSelectedTarget()
    {
        var state = SelectedState;

        // Before AttachSession/SetUnavailable, which report whether they have a script to work with.
        Chat.ScriptTextProvider = state?.Target.ScriptTextProvider;
        Chat.ScriptTextSetter = state?.Target.ScriptTextSetter;

        if (_unavailableReason is not null)
        {
            Chat.SetUnavailable(_unavailableReason);
        }
        else
        {
            Chat.AttachSession(state?.Session);
        }

        OnPropertyChanged(nameof(CanStartNewConversation));
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>A target together with the conversation it currently has, if any.</summary>
    private sealed class TargetState(ScriptChatTarget target)
    {
        public ScriptChatTarget Target { get; } = target;

        public ScriptChatSession? Session { get; set; }
    }
}
