using Avalonia;
using Avalonia.Controls;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Draws an image the user attached, small. Its <see cref="StyledElement.DataContext"/> is the
/// <see cref="ScriptChatImage"/>.
/// </summary>
internal sealed partial class ImageThumbnail : UserControl
{
    /// <summary>Cancelled when the image being decoded is no longer the one to draw.</summary>
    private CancellationTokenSource _decoding = new();

    /// <summary>Initialises a new instance of the <see cref="ImageThumbnail"/> class.</summary>
    public ImageThumbnail()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override async void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        _decoding.Cancel();
        _picture.Source = null;
        _problem.IsVisible = false;

        if (DataContext is not ScriptChatImage image)
        {
            return;
        }

        var decoding = _decoding = new CancellationTokenSource();
        var picture = await ImageDecoder.DecodeThumbnailAsync(image, decoding.Token).ConfigureAwait(true);

        if (decoding.IsCancellationRequested)
        {
            picture?.Dispose();
            return;
        }

        _picture.Source = picture;
        _problem.IsVisible = picture is null;
    }
}
