using System.ComponentModel;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// One image waiting to be sent: a small picture, the start of what the model will be told about
/// it, and buttons to remove it and to open it in a window.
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

    /// <summary>Raised when the user asks to see the image at full size, with all of its description.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>Gets the image shown.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ScriptChatImage? AttachedImage { get; private set; }

    /// <summary>Gets or sets a value indicating whether the user can remove the image.</summary>
    /// <remarks>
    /// Used instead of disabling the whole view, because the image can be opened at all times.
    /// </remarks>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanRemove
    {
        get => _removeButton.Enabled;
        set => _removeButton.Enabled = value;
    }

    /// <summary>Gets the picture drawn, or <see langword="null"/> before it is ready or when there cannot be one.</summary>
    internal Image? Picture => _pictureBox.Image;

    /// <summary>Shows an image. Called once for each view.</summary>
    /// <param name="image">The image to show.</param>
    public async void ShowImage(ScriptChatImage image)
    {
        AttachedImage = image;
        _descriptionLabel.Text = image.Description;
        _descriptionLabel.Visible = image.Description is not null;

        var picture = await ImageDecoder.DecodeThumbnailAsync(image, _disposing.Token).ConfigureAwait(true);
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

    private void OnOpenClick(object? sender, EventArgs e) => OpenRequested?.Invoke(this, EventArgs.Empty);
}
