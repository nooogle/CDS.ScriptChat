using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Keeps API keys in memory for as long as its host panel exists, for a platform with no built-in key store when
/// the host has not supplied one (D29). <see cref="ScriptChatSettingsPanel"/> tells the user so.
/// </summary>
internal sealed class SessionApiKeyStore : IApiKeyStore
{
    private readonly Dictionary<ScriptChatProvider, string> _keys = [];

    /// <inheritdoc />
    public string? Load(ScriptChatProvider provider) => _keys.GetValueOrDefault(provider);

    /// <inheritdoc />
    public void Save(ScriptChatProvider provider, string apiKey) => _keys[provider] = apiKey;

    /// <inheritdoc />
    public void Clear(ScriptChatProvider provider) => _keys.Remove(provider);

    /// <summary>Forgets every key.</summary>
    public void ClearAll() => _keys.Clear();
}
