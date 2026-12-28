using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Everything a settings panel does apart from drawing it (UC6): choosing a provider and model,
/// entering and storing the user's own API key, and checking that it works. Each UI package puts
/// a thin view over one of these (D28).
/// </summary>
/// <remarks>
/// <para>
/// The key is held only as long as it is on screen, and is written through
/// <see cref="IApiKeyStore"/> — never logged, never put in a status message, and never sent
/// anywhere but the provider's own SDK call (D3).
/// </para>
/// <para>
/// Call it from the UI thread only; its awaits deliberately resume on the caller's
/// <see cref="SynchronizationContext"/>.
/// </para>
/// <para>
/// Call <see cref="Dispose"/> when the settings are finished with, so that the key is not kept.
/// </para>
/// </remarks>
public sealed class ScriptChatSettingsController : INotifyPropertyChanged, IDisposable
{
    /// <summary>A client already built keeps its own copy, which forgetting cannot reach.</summary>
    private const string KeyStillInUse = " A chat already using it keeps it until you apply another key or close the app.";

    private readonly Dictionary<ScriptChatProvider, IReadOnlyList<string>> _fetchedModelIds = [];
    private IApiKeyStore? _keyStore;
    private ILoggerFactory? _loggerFactory;
    private ILogger _logger = NullLogger.Instance;
    private CancellationTokenSource? _modelFetchCancellation;
    private CancellationTokenSource? _connectionTestCancellation;
    private ScriptChatProvider _selectedProvider = ScriptChatProvider.Claude;
    private IReadOnlyList<string> _modelIds;
    private string _modelId;
    private string _apiKey = string.Empty;
    private string _statusText = string.Empty;
    private bool _isBusy;
    private bool _isDisposed;
    private ScriptChatProvider _appliedProvider;
    private string _appliedModelId;
    private string _appliedApiKey = string.Empty;

    /// <summary>Initialises a new instance of the <see cref="ScriptChatSettingsController"/> class.</summary>
    public ScriptChatSettingsController()
    {
        _modelIds = ScriptChatModels.ForProvider(_selectedProvider);
        _modelId = ScriptChatModels.DefaultForProvider(_selectedProvider);
        _appliedProvider = _selectedProvider;
        _appliedModelId = _modelId;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Raised when the user applies a configuration that is complete enough to use.
    /// </summary>
    public event EventHandler<ScriptChatConfigurationEventArgs>? ConfigurationApplied;

    /// <summary>Gets the providers to offer, in order.</summary>
    public IReadOnlyList<ScriptChatProvider> Providers { get; } = Enum.GetValues<ScriptChatProvider>();

    /// <summary>
    /// Gets or sets where API keys are kept between sessions. Leave unset to keep the entered key
    /// in memory only, until the provider is changed.
    /// </summary>
    public IApiKeyStore? KeyStore
    {
        get => _keyStore;
        set
        {
            _keyStore = _isDisposed ? null : value;
            LoadStoredKey();
            _ = RefreshModelsAsync();
        }
    }

    /// <summary>
    /// Gets or sets the factory the controller logs through, including the connection test it
    /// runs. <see langword="null"/> — the default — disables logging.
    /// </summary>
    /// <remarks>
    /// Never receives key material at any level, only a key's length (D3). Set this before
    /// <see cref="KeyStore"/> if you want the store's own load to be logged.
    /// </remarks>
    public ILoggerFactory? LoggerFactory
    {
        get => _loggerFactory;
        set
        {
            _loggerFactory = value;
            _logger = value?.CreateLogger(typeof(ScriptChatSettingsController)) ?? NullLogger.Instance;
        }
    }

    /// <summary>
    /// Gets or sets the chosen provider. Changing it resets the model to that provider's default
    /// and loads the key stored for it.
    /// </summary>
    public ScriptChatProvider SelectedProvider
    {
        get => _selectedProvider;
        set
        {
            if (_selectedProvider == value)
            {
                return;
            }

            ShowProvider(value, ScriptChatModels.DefaultForProvider(value));

            // Cleared first, so that a failure to read the key is still showing afterwards.
            StatusText = string.Empty;
            LoadStoredKey();

            _logger.ProviderSelectionChanged(value, ModelId.Trim(), HasApiKey);

            _ = RefreshModelsAsync();
        }
    }

    /// <summary>
    /// Gets the model IDs to suggest for <see cref="SelectedProvider"/>: the provider's own list
    /// once it has been fetched, a built-in one until then (D25).
    /// </summary>
    public IReadOnlyList<string> ModelIds
    {
        get => _modelIds;
        private set => SetField(ref _modelIds, value);
    }

    /// <summary>
    /// Gets or sets the model ID as entered. Free text, so that a model missing from
    /// <see cref="ModelIds"/> can still be used.
    /// </summary>
    [AllowNull]
    public string ModelId
    {
        get => _modelId;
        set => SetField(ref _modelId, value ?? string.Empty);
    }

    /// <summary>
    /// Gets or sets the API key as entered. A secret: a view shows it masked and passes it
    /// nowhere else (D3).
    /// </summary>
    [AllowNull]
    public string ApiKey
    {
        get => _apiKey;
        set
        {
            // A view that has not been disconnected yet must not put the key back.
            if (SetField(ref _apiKey, _isDisposed ? string.Empty : value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasApiKey));
            }
        }
    }

    /// <summary>Gets a value indicating whether a key has been entered or loaded.</summary>
    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// Gets a value indicating whether a connection test is running, during which the buttons
    /// should be disabled.
    /// </summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set => SetField(ref _isBusy, value);
    }

    /// <summary>Gets the status line. Never contains the key.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    /// <summary>
    /// Gets or sets where every new controller gets its live model list from. Tests replace it so
    /// that a stored key never reaches a real provider.
    /// </summary>
    internal static Func<ScriptChatProvider, string, CancellationToken, Task<IReadOnlyList<ScriptChatModelInfo>>> DefaultModelListSource { get; set; } =
        ScriptChatModelCatalog.ListModelsAsync;

    /// <summary>Gets or sets where this controller gets its live model list from.</summary>
    internal Func<ScriptChatProvider, string, CancellationToken, Task<IReadOnlyList<ScriptChatModelInfo>>> ModelListSource { get; set; } =
        DefaultModelListSource;

    /// <summary>Gets or sets what builds the client a connection test uses. Tests replace it.</summary>
    internal Func<ScriptChatClientOptions, ILoggerFactory?, IChatClient> ClientFactory { get; set; } =
        ScriptChatClientFactory.Create;

    /// <summary>Builds the client options from what is currently entered.</summary>
    /// <returns>The options, ready for <see cref="ScriptChatClientFactory.Create(ScriptChatClientOptions, ILoggerFactory?)"/>.</returns>
    /// <exception cref="InvalidOperationException">No API key or model has been entered.</exception>
    public ScriptChatClientOptions BuildClientOptions()
    {
        if (!HasApiKey)
        {
            throw new InvalidOperationException("No API key has been entered.");
        }

        var modelId = ModelId.Trim();
        if (modelId.Length == 0)
        {
            throw new InvalidOperationException("No model has been selected.");
        }

        return new ScriptChatClientOptions
        {
            Provider = SelectedProvider,
            ApiKey = ApiKey.Trim(),
            ModelId = modelId,
        };
    }

    /// <summary>
    /// Stores the key and raises <see cref="ConfigurationApplied"/>, or says on the status line
    /// what is missing or went wrong.
    /// </summary>
    public void Apply()
    {
        if (!TryBuildClientOptions(out var options) || !TryStoreKey(options))
        {
            return;
        }

        _appliedProvider = options.Provider;
        _appliedModelId = options.ModelId;
        _appliedApiKey = _keyStore is null ? options.ApiKey : string.Empty;

        StatusText = $"Applied {options.Provider} · {options.ModelId}.";
        _logger.ConfigurationApplied(options.Provider, options.ModelId, options.ApiKey.Length);
        ConfigurationApplied?.Invoke(this, new ScriptChatConfigurationEventArgs(options));

        _ = RefreshModelsAsync();
    }

    /// <summary>
    /// Shows the provider and model already in effect, such as those restored when the
    /// application started, in place of anything entered. <see cref="DiscardChanges"/> returns to
    /// them from then on.
    /// </summary>
    /// <param name="preference">The provider and model in effect.</param>
    /// <remarks>
    /// Call this before setting <see cref="KeyStore"/>, so that only the key for this provider is
    /// read.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="preference"/> is <see langword="null"/>.</exception>
    public void ShowApplied(ScriptChatProviderPreference preference)
    {
        ArgumentNullException.ThrowIfNull(preference);

        // A remembered provider can be one this build does not know, such as a newer version's.
        // The user has to be able to open the settings to choose another.
        if (!Enum.IsDefined(preference.Provider))
        {
            preference = new ScriptChatProviderPreference(ScriptChatProvider.Claude, null);
        }

        // A key kept only in memory belongs to the provider it was applied for.
        if (preference.Provider != _appliedProvider)
        {
            _appliedApiKey = string.Empty;
        }

        _appliedProvider = preference.Provider;
        _appliedModelId = string.IsNullOrWhiteSpace(preference.ModelId)
            ? ScriptChatModels.DefaultForProvider(preference.Provider)
            : preference.ModelId;

        DiscardChanges();
    }

    /// <summary>
    /// Puts back the provider, model and key last applied, or the starting ones if nothing has
    /// been, and abandons any connection test still running. Call it when the user leaves the
    /// settings, so that what they did not apply is not there when they come back.
    /// </summary>
    /// <remarks>A key removed with <see cref="ForgetKey"/> stays removed.</remarks>
    public void DiscardChanges()
    {
        _connectionTestCancellation?.Cancel();
        _modelFetchCancellation?.Cancel();

        if (_selectedProvider != _appliedProvider)
        {
            ShowProvider(_appliedProvider, _appliedModelId);
        }

        ModelId = _appliedModelId;
        StatusText = string.Empty;

        if (_keyStore is null)
        {
            ApiKey = _appliedApiKey;
        }
        else
        {
            LoadStoredKey();
        }

        _ = RefreshModelsAsync();
    }

    /// <summary>
    /// Sends one tiny request to check the key and model work, and reports the outcome on the
    /// status line. Never throws for a failed connection.
    /// </summary>
    /// <returns>A task that completes when the outcome is known.</returns>
    public async Task TestConnectionAsync()
    {
        if (!TryBuildClientOptions(out var options))
        {
            return;
        }

        IsBusy = true;
        StatusText = "Testing…";
        _logger.ConnectionTestStarted(options.Provider, options.ModelId);

        using var cancellation = new CancellationTokenSource();
        _connectionTestCancellation = cancellation;

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var client = ClientFactory(options, _loggerFactory);

            // Deliberately tiny: this is a credential and reachability check, not a warm-up.
            var response = await client
                .GetResponseAsync(
                    [new ChatMessage(ChatRole.User, "Reply with the single word: ok")],
                    new ChatOptions { MaxOutputTokens = 16 },
                    cancellation.Token)
                .ConfigureAwait(true);

            // A client may answer regardless, and the answer is about settings no longer shown.
            cancellation.Token.ThrowIfCancellationRequested();

            StatusText = string.IsNullOrWhiteSpace(response.Text)
                ? "Connected, but the provider returned nothing."
                : "Connection succeeded.";

            _logger.ConnectionTestSucceeded(
                stopwatch.ElapsedMilliseconds,
                options.Provider,
                response.Text?.Length ?? 0);

            _ = RefreshModelsAsync();
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // Neither shows the provider's exception as it is: rejecting a key, it can quote part
            // of it (D34).
            _logger.ConnectionTestFailed(stopwatch.ElapsedMilliseconds, options.Provider, ex.GetType().Name, ProviderFailure.StatusCodeOf(ex));
            StatusText = $"Connection failed: {ProviderFailure.Describe(ex)}";
        }
        finally
        {
            _connectionTestCancellation = null;
            IsBusy = false;
        }
    }

    /// <summary>Clears the entered key and removes the one stored for this provider.</summary>
    public void ForgetKey()
    {
        ApiKey = string.Empty;

        if (SelectedProvider == _appliedProvider)
        {
            _appliedApiKey = string.Empty;
        }

        if (_keyStore is null)
        {
            StatusText = "Key cleared." + KeyStillInUse;
            return;
        }

        try
        {
            _keyStore.Clear(SelectedProvider);
            StatusText = "Key removed." + KeyStillInUse;
        }
        catch (Exception ex)
        {
            _logger.ApiKeyStoreFailed("remove", SelectedProvider, ex.GetType().Name, ex.HResult);
            StatusText = $"Could not remove the stored key. {DescribeStoreFailure(ex)}";
        }
    }

    /// <summary>
    /// Clears the key and abandons anything still running. The key stays in <see cref="KeyStore"/>,
    /// and any chat already using it keeps it. No key can be entered or loaded afterwards.
    /// </summary>
    public void Dispose()
    {
        _isDisposed = true;
        _connectionTestCancellation?.Cancel();
        _modelFetchCancellation?.Cancel();
        _keyStore = null;
        _appliedApiKey = string.Empty;
        ApiKey = string.Empty;
        StatusText = string.Empty;
    }

    /// <summary>
    /// Replaces the built-in model list with the one the provider reports for the entered key,
    /// once per provider for the life of the controller. Any failure leaves the built-in list in
    /// place.
    /// </summary>
    internal async Task RefreshModelsAsync()
    {
        var provider = SelectedProvider;
        var apiKey = ApiKey.Trim();
        if (apiKey.Length == 0
            || !ScriptChatModelCatalog.CanListModels(provider)
            || _fetchedModelIds.ContainsKey(provider))
        {
            return;
        }

        _modelFetchCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _modelFetchCancellation = cancellation;

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var models = await ModelListSource(provider, apiKey, cancellation.Token).ConfigureAwait(true);
            _logger.ModelListFetched(provider, stopwatch.ElapsedMilliseconds, models.Count);

            if (models.Count == 0)
            {
                return;
            }

            var modelIds = models.Select(model => model.Id).ToArray();
            _fetchedModelIds[provider] = modelIds;

            if (SelectedProvider == provider)
            {
                ModelIds = modelIds;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.ModelListFetchFailed(provider, stopwatch.ElapsedMilliseconds, ex.GetType().Name, ProviderFailure.StatusCodeOf(ex));

            if (SelectedProvider == provider)
            {
                StatusText = $"Could not fetch the model list: {ProviderFailure.Describe(ex)}";
            }
        }
    }

    private void ShowProvider(ScriptChatProvider provider, string modelId)
    {
        _selectedProvider = provider;
        OnPropertyChanged(nameof(SelectedProvider));

        ModelIds = _fetchedModelIds.TryGetValue(provider, out var fetched)
            ? fetched
            : ScriptChatModels.ForProvider(provider);
        ModelId = modelId;
    }

    private void LoadStoredKey()
    {
        if (_keyStore is null)
        {
            // The entered key is not tied to a provider, so one left in place would be sent to
            // the newly selected one by the next test or model-list fetch.
            ApiKey = string.Empty;
            return;
        }

        try
        {
            ApiKey = _keyStore.Load(SelectedProvider);
        }
        catch (Exception ex)
        {
            _logger.ApiKeyStoreFailed("read", SelectedProvider, ex.GetType().Name, ex.HResult);
            ApiKey = string.Empty;
            StatusText = "Could not read the stored key. Enter it again.";
        }
    }

    private bool TryBuildClientOptions([NotNullWhen(true)] out ScriptChatClientOptions? options)
    {
        try
        {
            options = BuildClientOptions();
            return true;
        }
        catch (InvalidOperationException ex)
        {
            _logger.ConfigurationIncomplete(ex.Message);
            StatusText = ex.Message;
            options = null;
            return false;
        }
    }

    /// <summary>
    /// Says why a key store failed. Never its message, which a host's store could have put the key
    /// in (D34).
    /// </summary>
    private static string DescribeStoreFailure(Exception exception) =>
        exception is UnauthorizedAccessException ? "Access was refused." : "The key store failed.";

    private bool TryStoreKey(ScriptChatClientOptions options)
    {
        if (_keyStore is null)
        {
            return true;
        }

        try
        {
            _keyStore.Save(options.Provider, options.ApiKey);
            return true;
        }
        catch (Exception ex)
        {
            // By type alone, here and wherever the store is used: a host's store was handed the
            // key, and could put it in its message (D34).
            _logger.ApiKeyStoreFailed("store", options.Provider, ex.GetType().Name, ex.HResult);
            // A store may have to remove the previous key first, as Keychain does (D35).
            StatusText = $"Could not store the key, so it was not applied. {DescribeStoreFailure(ex)} A key stored earlier may have been removed.";
            return false;
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
