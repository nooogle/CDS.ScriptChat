using System.Runtime.InteropServices;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// An application name nothing else has, whose Keychain items are removed when this is disposed.
/// On macOS, creating one stops this process from ever showing a Keychain prompt: a call that
/// would have asked fails instead, so that a test can never wait for an answer.
/// </summary>
internal sealed class KeychainTestApp : IDisposable
{
    public KeychainTestApp()
    {
        if (OperatingSystem.IsMacOS() && SecKeychainSetUserInteractionAllowed(0) is var status and not 0)
        {
            throw new InvalidOperationException($"Could not turn Keychain prompts off (status {status}).");
        }
    }

    public string Name { get; } = $"CDS.ScriptChat.Tests.{Guid.NewGuid():N}";

    public void Dispose()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var store = KeychainApiKeyStore.ForApplication(Name);
        foreach (var provider in Enum.GetValues<ScriptChatProvider>())
        {
            store.Clear(provider);
        }
    }

    // Deprecated with no replacement for the login keychain, and process-wide, so for tests only.
    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainSetUserInteractionAllowed(byte state);
}
