namespace CDS.ScriptChat.Core;

/// <summary>
/// How much image data a conversation may hold. Anything over is refused with a reason, never
/// shrunk or left out (D39).
/// </summary>
/// <remarks>
/// <para>
/// Every image is sent again with each later message, so the limits are for the conversation and
/// not only for one message. They are set by Claude, the stricter provider: 10 MB for an image as
/// base64, which is 7.5 MB before encoding; tighter pixel limits once a request has more than 20
/// images; and 128 MB for a request. Checked against its documentation on 2026-12-28.
/// </para>
/// <para>Properties rather than constants, which would be compiled into the calling app (D37).</para>
/// </remarks>
public static class ScriptChatImageLimits
{
    /// <summary>Gets the most bytes one image may have: 7.5 MB.</summary>
    public static int MaxBytesPerImage => 7_500_000;

    /// <summary>Gets the most images one conversation may hold: 20.</summary>
    public static int MaxImages => 20;

    /// <summary>Gets the most image bytes one conversation may hold: 60 MB.</summary>
    public static long MaxTotalBytes => 60_000_000;

    /// <summary>Works out whether more images fit in a conversation.</summary>
    /// <param name="count">How many images there would be.</param>
    /// <param name="bytes">How many bytes they would have.</param>
    /// <returns>What to tell the user, or <see langword="null"/> when they fit.</returns>
    internal static string? DescribeExcess(int count, long bytes)
    {
        if (count > MaxImages)
        {
            return $"A conversation can hold at most {MaxImages} images. Remove some, or start a new conversation.";
        }

        return bytes > MaxTotalBytes
            ? $"The images in a conversation can add up to at most {MaxTotalBytes / 1_000_000} MB. Remove some, or start a new conversation."
            : null;
    }
}
