namespace CDS.ScriptChat.Core;

/// <summary>
/// The few macOS Keychain calls <see cref="KeychainApiKeyStore"/> makes, so that its handling of
/// every result can be tested on any platform.
/// </summary>
/// <remarks>
/// Each returns the operating system's own status code. An item is identified by its service and
/// account together.
/// </remarks>
internal interface IKeychain
{
    /// <summary>Adds an item. Fails if there is one already.</summary>
    /// <param name="service">The service the item belongs to.</param>
    /// <param name="account">The account within that service.</param>
    /// <param name="label">What the user sees the item called, in a prompt and in Keychain Access.</param>
    /// <param name="secret">The secret. The caller clears it.</param>
    /// <returns>The status code.</returns>
    int Add(string service, string account, string label, byte[] secret);

    /// <summary>Reads an item's secret, which can make macOS prompt the user.</summary>
    /// <param name="service">The service the item belongs to.</param>
    /// <param name="account">The account within that service.</param>
    /// <param name="secret">The secret, for the caller to clear, or empty if it was not read.</param>
    /// <returns>The status code.</returns>
    int Read(string service, string account, out byte[] secret);

    /// <summary>Deletes an item.</summary>
    /// <param name="service">The service the item belongs to.</param>
    /// <param name="account">The account within that service.</param>
    /// <returns>The status code.</returns>
    int Delete(string service, string account);
}
