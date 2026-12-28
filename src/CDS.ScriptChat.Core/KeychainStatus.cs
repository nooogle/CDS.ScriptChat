namespace CDS.ScriptChat.Core;

/// <summary>The Security framework status codes that <see cref="KeychainApiKeyStore"/> tells apart.</summary>
internal static class KeychainStatus
{
    /// <summary><c>errSecSuccess</c>.</summary>
    public const int Success = 0;

    /// <summary><c>errSecItemNotFound</c>.</summary>
    public const int ItemNotFound = -25300;

    /// <summary><c>errSecUserCanceled</c>: the user dismissed the prompt.</summary>
    public const int UserCancelled = -128;

    /// <summary><c>errSecAuthFailed</c>: refused, by the user or because this app is not trusted with the item.</summary>
    public const int AuthFailed = -25293;

    /// <summary><c>errSecInvalidOwnerEdit</c>: the item is another program's, and may not be removed.</summary>
    public const int InvalidOwnerEdit = -25244;

    /// <summary><c>errSecInteractionNotAllowed</c>: locked, with nobody to ask, as over SSH.</summary>
    public const int InteractionNotAllowed = -25308;

    /// <summary><c>errSecInteractionRequired</c>: a prompt is needed and cannot be shown.</summary>
    public const int InteractionRequired = -25315;
}
