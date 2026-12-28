namespace CDS.ScriptChat.Core;

/// <summary>
/// Stores the user's own API keys between sessions. Bring-your-own-key only: a key belongs to
/// the user, is never bundled with the app, and is never sent anywhere except the provider's
/// own SDK call (D3).
/// </summary>
public interface IApiKeyStore
{
    /// <summary>
    /// Loads the stored key for a provider.
    /// </summary>
    /// <param name="provider">The provider whose key to load.</param>
    /// <returns>The key, or <see langword="null"/> when none is stored.</returns>
    /// <exception cref="IOException">The store could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The store refused access.</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// The key could not be decrypted. Throw for a key that exists but cannot be read, rather than
    /// returning <see langword="null"/>, so that the user is told. Any exception is handled that way,
    /// and only its type and code are logged.
    /// </exception>
    string? Load(ScriptChatProvider provider);

    /// <summary>
    /// Stores a key for a provider, replacing any previous one. Must throw if the key was not
    /// stored, because returning is taken to mean that it was.
    /// </summary>
    /// <param name="provider">The provider the key belongs to.</param>
    /// <param name="apiKey">The key to store.</param>
    /// <exception cref="IOException">The key could not be stored.</exception>
    /// <exception cref="UnauthorizedAccessException">The store refused access, and the user is told so.</exception>
    void Save(ScriptChatProvider provider, string apiKey);

    /// <summary>
    /// Removes the stored key for a provider. Removing a key that is not there is not an error.
    /// </summary>
    /// <param name="provider">The provider whose key to remove.</param>
    /// <exception cref="IOException">The key could not be removed.</exception>
    /// <exception cref="UnauthorizedAccessException">The store refused access, and the user is told so.</exception>
    void Clear(ScriptChatProvider provider);
}
