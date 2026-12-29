using System.Drawing.Drawing2D;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.WinForms;

/// <summary>Makes small pictures of the images a user attached.</summary>
/// <remarks>
/// Only for images the user chose. Images named in a reply are never drawn (D32).
/// </remarks>
internal static class ThumbnailDecoder
{
    /// <summary>The longest edge kept in memory, enough to be sharp at 300% scaling.</summary>
    private const int MaxEdge = 256;

    /// <summary>
    /// The most pixels to decode, which takes 256 MB while it is being done. Enough for a photo
    /// from any phone.
    /// </summary>
    private const long MaxPixelsToDecode = 64_000_000;

    /// <summary>Lets one image be decoded at a time, so that attaching many cannot use up the memory.</summary>
    private static readonly SemaphoreSlim s_decoding = new(1);

    /// <summary>Decodes an image away from the calling thread.</summary>
    /// <param name="image">The image to draw.</param>
    /// <param name="cancellationToken">Cancelled when the picture is no longer wanted.</param>
    /// <returns>
    /// The picture, which the caller disposes, or <see langword="null"/> when it is damaged, too
    /// large, no longer wanted, or a kind that Windows Forms cannot draw, such as WebP.
    /// </returns>
    public static Task<Bitmap?> DecodeAsync(ScriptChatImage image, CancellationToken cancellationToken) => Task.Run(async () =>
    {
        // Held only on this side, so that a window whose message loop has ended cannot keep it.
        await s_decoding.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            return cancellationToken.IsCancellationRequested ? null : TryDecode(image);
        }
        finally
        {
            s_decoding.Release();
        }
    }, CancellationToken.None);

    private static Bitmap? TryDecode(ScriptChatImage image)
    {
        Bitmap? thumbnail = null;
        try
        {
            using var stream = new MemoryStream(image.Data.ToArray(), writable: false);

            // Without validation only the header is read. A file of a few megabytes can hold a
            // picture that needs gigabytes of memory to draw.
            using var full = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
            if ((long)full.Width * full.Height > MaxPixelsToDecode)
            {
                return null;
            }

            var scale = Math.Min(1.0, (double)MaxEdge / Math.Max(full.Width, full.Height));
            thumbnail = new Bitmap(Math.Max(1, (int)(full.Width * scale)), Math.Max(1, (int)(full.Height * scale)));
            using var graphics = Graphics.FromImage(thumbnail);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(full, new Rectangle(Point.Empty, thumbnail.Size));
            return thumbnail;
        }
        catch (Exception)
        {
            // Damaged, or a kind that cannot be drawn here. The provider decides whether it can be
            // read, so it is still attached, and the user is told that it cannot be shown.
            thumbnail?.Dispose();
            return null;
        }
    }
}
