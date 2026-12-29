using System.ComponentModel;

using CDS.ImageDisplay.WinForms.BitmapDisplay;
using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// Shows an attached image at any zoom, and below it everything the model is told about it, as plain text that can
/// be scrolled.
/// </summary>
[ToolboxItem(false)]
internal sealed partial class AttachedImageForm : Form
{
    private readonly CancellationTokenSource _disposing = new();

    // Where the fitted picture was when the left button went down on it, or null.
    private RectangleF? _fittedWhenPressed;

    /// <summary>Initialises a new instance of the <see cref="AttachedImageForm"/> class.</summary>
    public AttachedImageForm()
    {
        InitializeComponent();
    }

    /// <summary>Shows an image. Called once for each form. The picture appears when it has been decoded.</summary>
    /// <param name="image">The image to show.</param>
    public async void ShowImage(ScriptChatImage image)
    {
        ShowDescription(image.Description);

        using var picture = await ImageDecoder.DecodeFullSizeAsync(image, _disposing.Token).ConfigureAwait(true);
        if (IsDisposed) { return; }

        var isShown = picture is not null && TrySetImage(picture);
        _imagePanel.Visible = isShown;
        _noPreviewLabel.Visible = !isShown;
        _fitButton.Enabled = isShown;
        _actualSizeButton.Enabled = isShown;
    }

    private bool TrySetImage(Bitmap picture)
    {
        try
        {
            _imagePanel.SetImage(picture);
            return true;
        }
        catch (Exception)
        {
            // The panel makes its own copy, and there may not be the memory for another one. The caller is async void,
            // so this would otherwise end the host app.
            return false;
        }
    }

    private void ShowDescription(string? description)
    {
        _splitContainer.Panel2Collapsed = description is null;
        if (description is null) { return; }

        // A text box breaks lines only at CR LF, and stops at a null character, which would hide the rest.
        _descriptionTextBox.Text = description.ReplaceLineEndings("\r\n").Replace('\0', '\u2400');

        // Otherwise it would open with all of the text selected.
        _descriptionTextBox.Select(0, 0);
        ActiveControl = _descriptionTextBox;
    }

    // The panel zooms and pans only in Free mode, but only the fitted mode follows the window's size. It raises these
    // before it acts on them, so the first turn of the wheel or drag already counts. Before there is a picture they
    // must do nothing, or it would not be fitted when it arrives.
    private void OnImagePanelMouseWheel(object? sender, MouseEventArgs e)
    {
        if (_imagePanel.AnythingToDisplay) { _imagePanel.DisplayMode = BitmapDisplayMode.Free; }
    }

    private void OnImagePanelMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _imagePanel.AnythingToDisplay && _imagePanel.DisplayMode == BitmapDisplayMode.FitToWindowCentred)
        {
            _fittedWhenPressed = _imagePanel.PaintRect;
            _imagePanel.DisplayMode = BitmapDisplayMode.Free;
        }
    }

    private void OnImagePanelMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) { return; }

        // A click that moved nothing must not stop it following the window's size.
        if (_fittedWhenPressed == _imagePanel.PaintRect) { _imagePanel.DisplayMode = BitmapDisplayMode.FitToWindowCentred; }

        _fittedWhenPressed = null;
    }

    private void OnFitClick(object? sender, EventArgs e) => _imagePanel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;

    private void OnActualSizeClick(object? sender, EventArgs e)
    {
        _imagePanel.DisplayMode = BitmapDisplayMode.Free;
        _imagePanel.CentreImageActualSize();
    }
}
