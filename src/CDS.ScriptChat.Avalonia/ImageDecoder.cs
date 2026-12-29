using Avalonia;
using Avalonia.Media.Imaging;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>Decodes the images a user attached, one at a time and away from the UI thread.</summary>
/// <remarks>
/// Only for images the user chose. Images named in a reply are never drawn (D32).
/// </remarks>
internal static class ImageDecoder
{
    /// <summary>The longest edge of a thumbnail, enough to be sharp on a high-resolution screen.</summary>
    private const int MaxThumbnailEdge = 640;

    /// <summary>
    /// The most pixels to decode, which takes 256 MB while it is being done. Enough for a photo
    /// from any phone.
    /// </summary>
    private const long MaxPixelsToDecode = 64_000_000;

    /// <summary>Lets one image be decoded at a time, so that attaching many cannot use up the memory.</summary>
    private static readonly SemaphoreSlim s_decoding = new(1);

    /// <summary>Works out from its header whether an image is small enough to decode.</summary>
    /// <param name="image">The image to check.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public static bool CanDecode(ScriptChatImage image) =>
        ImageDimensions.CountPixels(image.Data.Span) is <= MaxPixelsToDecode;

    /// <summary>Makes a small picture of an image.</summary>
    /// <param name="image">The image to draw.</param>
    /// <param name="cancellationToken">Cancelled when the picture is no longer wanted.</param>
    /// <returns>
    /// The picture, which the caller disposes, or <see langword="null"/> when it is damaged, too
    /// large, no longer wanted, or a kind this platform cannot draw.
    /// </returns>
    public static Task<Bitmap?> DecodeThumbnailAsync(ScriptChatImage image, CancellationToken cancellationToken) =>
        UseAsync(image, Shrink, cancellationToken);

    /// <summary>
    /// Decodes an image at full size and hands it over on a worker thread. No other image is
    /// decoded until <paramref name="use"/> has returned.
    /// </summary>
    /// <typeparam name="T">What is made from the picture.</typeparam>
    /// <param name="image">The image to decode.</param>
    /// <param name="use">
    /// Makes something from the picture, which is disposed afterwards unless it is what is returned.
    /// </param>
    /// <param name="cancellationToken">Cancelled when the result is no longer wanted.</param>
    /// <returns>
    /// What <paramref name="use"/> returned, or the default when there is no picture for the reasons
    /// <see cref="DecodeThumbnailAsync"/> gives, or <paramref name="use"/> failed. Never throws,
    /// because the callers are event handlers and it would end the host app.
    /// </returns>
    public static Task<T?> UseAsync<T>(ScriptChatImage image, Func<Bitmap, T> use, CancellationToken cancellationToken) => Task.Run(async () =>
    {
        // Held only on this side, so that a UI thread that has stopped cannot keep it.
        await s_decoding.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            return cancellationToken.IsCancellationRequested || !CanDecode(image) ? default : DecodeAndUse(image, use);
        }
        catch (Exception)
        {
            // Damaged, a kind this platform cannot draw, or too little memory. The provider decides
            // whether it can be read, so it is still attached, and the user is told that it cannot
            // be shown.
            return default;
        }
        finally
        {
            s_decoding.Release();
        }
    }, CancellationToken.None);

    private static T DecodeAndUse<T>(ScriptChatImage image, Func<Bitmap, T> use)
    {
        using var stream = new MemoryStream(image.Data.ToArray(), writable: false);
        var full = new Bitmap(stream);
        var isKept = false;
        try
        {
            var result = use(full);
            isKept = ReferenceEquals(result, full);
            return result;
        }
        finally
        {
            if (!isKept) { full.Dispose(); }
        }
    }

    private static Bitmap Shrink(Bitmap full)
    {
        var longest = Math.Max(full.PixelSize.Width, full.PixelSize.Height);
        if (longest <= MaxThumbnailEdge) { return full; }

        var scale = (double)MaxThumbnailEdge / longest;
        return full.CreateScaledBitmap(new PixelSize(
            Math.Max(1, (int)(full.PixelSize.Width * scale)),
            Math.Max(1, (int)(full.PixelSize.Height * scale))));
    }
}
