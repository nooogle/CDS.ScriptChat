using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Draws an image the user attached, small. Its <see cref="StyledElement.DataContext"/> is the
/// <see cref="ScriptChatImage"/>.
/// </summary>
/// <remarks>
/// Only for images the user chose. Images named in a reply are never drawn (D32).
/// </remarks>
internal sealed partial class ImageThumbnail : UserControl
{
    /// <summary>The longest edge kept in memory, enough to be sharp on a high-resolution screen.</summary>
    private const int MaxEdge = 640;

    /// <summary>
    /// The most pixels to decode, which takes 256 MB while it is being done. Enough for a photo
    /// from any phone.
    /// </summary>
    private const long MaxPixelsToDecode = 64_000_000;

    /// <summary>Lets one image be decoded at a time, so that attaching many cannot use up the memory.</summary>
    private static readonly SemaphoreSlim s_decoding = new(1);

    /// <summary>Initialises a new instance of the <see cref="ImageThumbnail"/> class.</summary>
    public ImageThumbnail()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override async void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        var image = DataContext as ScriptChatImage;
        _picture.Source = null;
        _problem.IsVisible = false;

        if (image is null)
        {
            return;
        }

        Bitmap? bitmap = null;
        await s_decoding.WaitAsync().ConfigureAwait(true);
        try
        {
            // It may have been removed while it waited its turn.
            if (ReferenceEquals(DataContext, image))
            {
                // Away from the UI thread, because a large photo takes long enough to notice.
                bitmap = await Task.Run(() => TryDecode(image)).ConfigureAwait(true);
            }
        }
        finally
        {
            s_decoding.Release();
        }

        if (!ReferenceEquals(DataContext, image))
        {
            bitmap?.Dispose();
            return;
        }

        _picture.Source = bitmap;
        _problem.IsVisible = bitmap is null;
    }

    /// <summary>Works out from its header whether an image is small enough to decode.</summary>
    /// <param name="image">The image to check.</param>
    internal static bool CanDecode(ScriptChatImage image) =>
        ImageDimensions.CountPixels(image.Data.Span) is <= MaxPixelsToDecode;

    private static Bitmap? TryDecode(ScriptChatImage image)
    {
        if (!CanDecode(image))
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(image.Data.ToArray(), writable: false);
            var full = new Bitmap(stream);
            var longest = Math.Max(full.PixelSize.Width, full.PixelSize.Height);

            if (longest <= MaxEdge)
            {
                return full;
            }

            using (full)
            {
                var scale = (double)MaxEdge / longest;
                return full.CreateScaledBitmap(new PixelSize(
                    Math.Max(1, (int)(full.PixelSize.Width * scale)),
                    Math.Max(1, (int)(full.PixelSize.Height * scale))));
            }
        }
        catch (Exception)
        {
            // Damaged, or a kind this platform cannot draw. The provider decides whether it can be
            // read, so it is still attached, and the user is told that it cannot be shown.
            return null;
        }
    }
}
