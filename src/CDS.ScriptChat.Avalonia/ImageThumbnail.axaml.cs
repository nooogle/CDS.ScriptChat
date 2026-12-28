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
    private const int MaxPixels = 640;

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

        // Away from the UI thread, because a large photo takes long enough to notice.
        var bitmap = await Task.Run(() => TryDecode(image)).ConfigureAwait(true);

        if (!ReferenceEquals(DataContext, image))
        {
            bitmap?.Dispose();
            return;
        }

        _picture.Source = bitmap;
        _problem.IsVisible = bitmap is null;
    }

    private static Bitmap? TryDecode(ScriptChatImage image)
    {
        try
        {
            using var stream = new MemoryStream(image.Data.ToArray(), writable: false);
            var full = new Bitmap(stream);
            var longest = Math.Max(full.PixelSize.Width, full.PixelSize.Height);

            if (longest <= MaxPixels)
            {
                return full;
            }

            using (full)
            {
                var scale = (double)MaxPixels / longest;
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
