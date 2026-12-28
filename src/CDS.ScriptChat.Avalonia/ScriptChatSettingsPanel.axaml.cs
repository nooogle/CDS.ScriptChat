using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using CDS.ScriptChat.Core;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// BYOK onboarding (UC6): choose a provider and model, enter your own API key, and check it
/// works before using it.
/// </summary>
/// <remarks>
/// <para>
/// The key is held only as long as it is on screen, and is written through
/// <see cref="IApiKeyStore"/> — never logged, never put in a status message, and never sent
/// anywhere but the provider's own SDK call (D3). Only drawing is handled here; the behaviour is
/// <see cref="ScriptChatSettingsController"/>'s (D28).
/// </para>
/// <para>
/// <see cref="ScriptChatHostPanel.UseStoredKey(string)"/> shows one of these in a window of its
/// own. Use this directly only to put the settings somewhere else, and call
/// <see cref="Dispose()"/> when they are finished with.
/// </para>
/// <para>
/// Creating one filters content out of Avalonia's log for the whole app. See
/// <see cref="AvaloniaLogFilter"/>.
/// </para>
/// </remarks>
public partial class ScriptChatSettingsPanel : UserControl, IDisposable
{
    // Runs before the first panel exists, so that nothing about one is logged unfiltered (D33).
    static ScriptChatSettingsPanel()
    {
        AvaloniaLogFilter.EnsureInstalled();
    }

    /// <summary>Initialises a new instance of the <see cref="ScriptChatSettingsPanel"/> class.</summary>
    public ScriptChatSettingsPanel()
    {
        AvaloniaLogFilter.EnsureInstalled();

        // Subscribed before the bindings, so that the log filter has been checked by the time a
        // key reaches the box.
        Controller.PropertyChanged += OnControllerPropertyChanged;
        Controller.ConfigurationApplied += OnControllerConfigurationApplied;

        InitializeComponent();

        // On the way down, because the text box handles these itself.
        _apiKeyTextBox.AddHandler(KeyDownEvent, OnApiKeyKeyDown, RoutingStrategies.Tunnel);
        _apiKeyTextBox.AddHandler(TextInputEvent, OnApiKeyTextInput, RoutingStrategies.Tunnel);

        _root.DataContext = Controller;
    }

    /// <summary>
    /// Raised when the user applies a configuration that is complete enough to use.
    /// </summary>
    public event EventHandler<ScriptChatConfigurationEventArgs>? ConfigurationApplied;

    /// <summary>
    /// Gets or sets where API keys are kept between sessions. Leave unset to keep the entered key
    /// in memory only, until the provider is changed.
    /// </summary>
    public IApiKeyStore? KeyStore
    {
        get => Controller.KeyStore;
        set
        {
            Controller.KeyStore = value;
            _temporaryKeyNote.IsVisible = value is null or SessionApiKeyStore;
        }
    }

    /// <summary>
    /// Gets or sets the factory the panel logs through, including the connection test it runs.
    /// <see langword="null"/> — the default — disables logging.
    /// </summary>
    /// <remarks>
    /// Never receives key material at any level, only a key's length (D3). Set this before
    /// <see cref="KeyStore"/> if you want the store's own load to be logged.
    /// </remarks>
    public ILoggerFactory? LoggerFactory
    {
        get => Controller.LoggerFactory;
        set => Controller.LoggerFactory = value;
    }

    /// <summary>Gets the provider currently selected.</summary>
    public ScriptChatProvider SelectedProvider => Controller.SelectedProvider;

    /// <summary>Gets the model ID currently entered or selected.</summary>
    public string SelectedModelId => Controller.ModelId.Trim();

    /// <summary>
    /// Gets a value indicating whether a key is present for the selected provider — without
    /// exposing the key itself.
    /// </summary>
    public bool HasApiKey => Controller.HasApiKey;

    /// <summary>Gets what this panel is a view over.</summary>
    internal ScriptChatSettingsController Controller { get; } = new();

    /// <summary>
    /// Builds the client options from what is currently on screen.
    /// </summary>
    /// <returns>The options, ready for <see cref="ScriptChatClientFactory.Create(ScriptChatClientOptions, ILoggerFactory?)"/>.</returns>
    /// <exception cref="InvalidOperationException">No API key or model has been entered.</exception>
    public ScriptChatClientOptions BuildClientOptions() => Controller.BuildClientOptions();

    /// <summary>
    /// Shows the provider and model already in effect, in place of anything entered. Set
    /// <see cref="KeyStore"/> after calling this, so that only the key for this provider is read.
    /// </summary>
    /// <param name="preference">The provider and model in effect.</param>
    /// <exception cref="ArgumentNullException"><paramref name="preference"/> is <see langword="null"/>.</exception>
    public void ShowApplied(ScriptChatProviderPreference preference) => Controller.ShowApplied(preference);

    /// <summary>
    /// Puts back the provider, model and key last applied. A host that hides this panel and shows
    /// it again calls this when hiding it.
    /// </summary>
    public void DiscardChanges() => Controller.DiscardChanges();

    /// <summary>
    /// Clears the key from the panel, abandons any connection test, and disconnects the panel. The
    /// key stays in <see cref="KeyStore"/>.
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

    /// <summary>Releases what the panel holds.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        AvaloniaLogFilter.EnsureInstalled();
        Controller.PropertyChanged -= OnControllerPropertyChanged;
        Controller.ConfigurationApplied -= OnControllerConfigurationApplied;

        // The store goes first, so that nothing below reads a key from it or removes one. A key
        // applied with no store is held for its provider: forgetting drops it if that provider is
        // showing, and moving to the one that is showing drops it if not. Only then is anything
        // still running abandoned, or the key would be put back and used to ask for models.
        Controller.KeyStore = null;
        Controller.ForgetKey();
        Controller.ShowApplied(new ScriptChatProviderPreference(Controller.SelectedProvider, null));

        _root.DataContext = null;
        _root.IsEnabled = false;
        _apiKeyTextBox.Clear();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();
        base.OnAttachedToVisualTree(e);
    }

    private void OnControllerPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        AvaloniaLogFilter.EnsureInstalled();

    private void OnControllerConfigurationApplied(object? sender, ScriptChatConfigurationEventArgs e) =>
        ConfigurationApplied?.Invoke(this, e);

    private void OnApiKeyKeyDown(object? sender, KeyEventArgs e) => AvaloniaLogFilter.EnsureInstalled();

    private void OnApiKeyTextInput(object? sender, TextInputEventArgs e) => AvaloniaLogFilter.EnsureInstalled();

    private void OnApiKeyPasting(object? sender, RoutedEventArgs e) => AvaloniaLogFilter.EnsureInstalled();

    private void OnApplyButtonClick(object? sender, RoutedEventArgs e) => Controller.Apply();

    private async void OnTestButtonClick(object? sender, RoutedEventArgs e)
    {
        await Controller.TestConnectionAsync().ConfigureAwait(true);
    }

    private void OnForgetKeyButtonClick(object? sender, RoutedEventArgs e) => Controller.ForgetKey();
}
