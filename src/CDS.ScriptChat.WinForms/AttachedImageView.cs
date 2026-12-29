using System.ComponentModel;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// One image waiting to be sent: a small picture, what the model will be told about it, and a
/// button to remove it.
/// </summary>
[ToolboxItem(false)]
internal sealed partial class AttachedImageView : UserControl
{
    private readonly CancellationTokenSource _disposing = new();

    /// <summary>Initialises a new instance of the <see cref="AttachedImageView"/> class.</summary>
    public AttachedImageView()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the user presses the remove button.</summary>
    public event EventHandler? RemoveRequested;

    /// <summary>Gets the image shown.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ScriptChatImage? AttachedImage { get; private set; }

    /// <summary>Gets the picture drawn, or <see langword="null"/> before it is ready or when there cannot be one.</summary>
    internal Image? Picture => _pictureBox.Image;

    /// <summary>Shows an image. Called once for each view.</summary>
    /// <param name="image">The image to show.</param>
    public async void ShowImage(ScriptChatImage image)
    {
        AttachedImage = image;
        _descriptionLabel.Text = image.Description;
        _descriptionLabel.Visible = image.Description is not null;

        var picture = await ThumbnailDecoder.DecodeAsync(image, _disposing.Token).ConfigureAwait(true);
        if (IsDisposed)
        {
            picture?.Dispose();
            return;
        }

        _pictureBox.Image = picture;
        _pictureBox.Visible = picture is not null;
        _noPreviewLabel.Visible = picture is null;
    }

    private void OnRemoveButtonClick(object? sender, EventArgs e) => RemoveRequested?.Invoke(this, EventArgs.Empty);
}
