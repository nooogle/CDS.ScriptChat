using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Stores API keys in the current user's macOS login keychain (D29).
/// </summary>
/// <remarks>
/// <para>
/// There is one item per application and provider: the service is the application name followed by
/// <c>.scriptchat</c>, and the account is the provider's name. Items stay on this Mac; they are
/// never synchronised through iCloud.
/// </para>
/// <para>
/// macOS trusts an item to the app that saved it, going by its code signature. An app without a
/// stable signature can be a stranger to a key saved by its earlier build, and macOS then asks the
/// user. Saving the key again makes it the new build's own. An app started as
/// <c>dotnet App.dll</c> shares the signature of <c>dotnet</c>, so its keys can be read by
/// anything else started that way.
/// </para>
/// <para>
/// <b>Any call can block while macOS asks the user something</b>, such as to unlock the keychain.
/// </para>
/// <para>
/// Keys are never logged, at any level, in any form. The log records which item was used, the
/// status codes macOS returned, and how long the key was. No exception this class throws contains
/// key material.
/// </para>
/// </remarks>
public sealed class KeychainApiKeyStore : IApiKeyStore
{
    /// <summary>Throws on bad input rather than quietly storing or returning a different key.</summary>
    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly IKeychain _keychain;
    private readonly string _applicationName;
    private readonly string _service;
    private readonly ILogger _logger;

    /// <summary>Initialises a new instance of the <see cref="KeychainApiKeyStore"/> class.</summary>
    /// <param name="keychain">The keychain to use. Tests supply their own.</param>
    /// <param name="applicationName">The host application's name.</param>
    /// <param name="logger">Where to record what happened.</param>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    internal KeychainApiKeyStore(IKeychain keychain, string applicationName, ILogger? logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);
        _keychain = keychain;
        _applicationName = applicationName;
        _service = applicationName + ".scriptchat";
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Creates a store in the current user's login keychain.</summary>
    /// <param name="applicationName">
    /// The host application's name, used to keep its keys separate from other apps that embed
    /// this library. The user sees it if macOS asks about the key.
    /// </param>
    /// <returns>A store for that application's keys.</returns>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    /// <exception cref="PlatformNotSupportedException">This is not macOS.</exception>
    [SupportedOSPlatform("macos")]
    public static KeychainApiKeyStore ForApplication(string applicationName)
    {
        return ForApplication(applicationName, logger: null);
    }

    /// <summary>Creates a store in the current user's login keychain, logging what it does.</summary>
    /// <param name="applicationName">
    /// The host application's name, used to keep its keys separate from other apps that embed
    /// this library. The user sees it if macOS asks about the key.
    /// </param>
    /// <param name="logger">Where to record load, save, and clear outcomes. Never receives key material.</param>
    /// <returns>A store for that application's keys.</returns>
    /// <exception cref="ArgumentException"><paramref name="applicationName"/> is empty or whitespace.</exception>
    /// <exception cref="PlatformNotSupportedException">This is not macOS.</exception>
    [SupportedOSPlatform("macos")]
    public static KeychainApiKeyStore ForApplication(string applicationName, ILogger? logger)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("Keychain is only available on macOS.");
        }

        return new KeychainApiKeyStore(new NativeKeychain(), applicationName, logger);
    }

    /// <inheritdoc />
    public string? Load(ScriptChatProvider provider)
    {
        var status = _keychain.Read(_service, Account(provider), out var secret);
        try
        {
            if (status == KeychainStatus.ItemNotFound)
            {
                _logger.ApiKeyNotStored(provider, Location);
                return null;
            }

            ThrowIfFailed(status, "read", provider);

            var apiKey = Decode(secret, provider);
            _logger.ApiKeyLoaded(provider, apiKey.Length);
            return apiKey;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The previous key is removed first. If the new one then cannot be stored, neither is.
    /// </remarks>
    public void Save(ScriptChatProvider provider, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        var secret = Encode(apiKey);
        try
        {
            // Never updated in place. macOS lets another build of the app do that and reports
            // success, but then neither build can read the key (measured on macOS 27.3.1, D35). A
            // new item belongs to whoever adds it.
            Delete(provider, "replace");

            var label = $"{_applicationName} – {provider} API key";
            ThrowIfFailed(_keychain.Add(_service, Account(provider), label, secret), "store", provider);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }

        _logger.ApiKeySaved(provider, Location, apiKey.Length);
    }

    /// <inheritdoc />
    public void Clear(ScriptChatProvider provider)
    {
        var existed = Delete(provider, "remove");
        _logger.ApiKeyCleared(provider, existed);
    }

    /// <summary>Where the log says the key is.</summary>
    private string Location => $"keychain item {_service}";

    /// <summary>The enum name is a fixed identifier, as in the file names of <see cref="DpapiApiKeyStore"/>.</summary>
    private static string Account(ScriptChatProvider provider) => provider.ToString();

    private bool Delete(ScriptChatProvider provider, string operation)
    {
        var status = _keychain.Delete(_service, Account(provider));
        if (status == KeychainStatus.ItemNotFound)
        {
            return false;
        }

        ThrowIfFailed(status, operation, provider);
        return true;
    }

    private static byte[] Encode(string apiKey)
    {
        try
        {
            return s_strictUtf8.GetBytes(apiKey);
        }
        catch (EncoderFallbackException)
        {
            // Not passed on, because it quotes the character.
        }

        throw new ArgumentException("The key is not valid text.", nameof(apiKey));
    }

    private string Decode(byte[] secret, ScriptChatProvider provider)
    {
        try
        {
            // An empty item is not the same as having no key, and must not look like it.
            if (secret.Length > 0)
            {
                return s_strictUtf8.GetString(secret);
            }
        }
        catch (DecoderFallbackException)
        {
            // Not passed on, because it holds some of the bytes.
        }

        _logger.KeychainItemUnreadable(provider, secret.Length);
        throw new CryptographicException("The Keychain item is not a valid key.");
    }

    /// <summary>
    /// Turns a failure into one of the exceptions <see cref="IApiKeyStore"/> names, with the status
    /// code as its <see cref="Exception.HResult"/>.
    /// </summary>
    private void ThrowIfFailed(int status, string operation, ScriptChatProvider provider)
    {
        if (status == KeychainStatus.Success)
        {
            return;
        }

        _logger.KeychainFailed(operation, provider, status);

        throw status switch
        {
            KeychainStatus.UserCancelled
                or KeychainStatus.AuthFailed
                or KeychainStatus.InvalidOwnerEdit
                or KeychainStatus.InteractionNotAllowed
                or KeychainStatus.InteractionRequired =>
                new UnauthorizedAccessException($"Keychain refused access (status {status}).") { HResult = status },
            _ => new IOException($"Keychain failed (status {status}).", status),
        };
    }
}
