namespace CDS.ScriptChat.Core;

/// <summary>
/// The default model per provider, and the model choices the settings panel falls back to when
/// <see cref="ScriptChatModelCatalog"/> cannot fetch the live list (D25).
/// </summary>
public static class ScriptChatModels
{
    private static readonly string[] s_claudeModels =
    [
        "claude-opus-5-6",
        "claude-fable-5-2",
        "claude-sonnet-5-6",
        "claude-haiku-5-5",
    ];

    private static readonly string[] s_openAIModels =
    [
        "gpt-6-sol",
        "gpt-6-astra",
        "gpt-6-luna",
    ];

    private static readonly string[] s_grokModels =
    [
        "grok-4.7",
    ];

    /// <summary>Gets the default Claude model.</summary>
    /// <remarks>
    /// A property rather than a constant, which would be compiled into the calling app and stay
    /// there when this library is updated. The current default, Opus 5.6, needs an API
    /// organisation with 30-day data retention; one with zero data retention gets a 400.
    /// </remarks>
    public static string ClaudeDefault => s_claudeModels[0];

    /// <summary>
    /// Gets the suggested model IDs for a provider, default first.
    /// </summary>
    /// <param name="provider">The provider to list models for.</param>
    /// <returns>The suggested model IDs.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="provider"/> is not a known provider.</exception>
    public static IReadOnlyList<string> ForProvider(ScriptChatProvider provider) => provider switch
    {
        ScriptChatProvider.Claude => s_claudeModels,
        ScriptChatProvider.OpenAI => s_openAIModels,
        ScriptChatProvider.Grok => s_grokModels,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown provider."),
    };

    /// <summary>
    /// Gets the default model ID for a provider.
    /// </summary>
    /// <param name="provider">The provider to get the default for.</param>
    /// <returns>The default model ID.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="provider"/> is not a known provider.</exception>
    public static string DefaultForProvider(ScriptChatProvider provider) => ForProvider(provider)[0];
}
