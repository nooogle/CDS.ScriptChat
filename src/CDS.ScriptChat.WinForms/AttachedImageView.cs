using System.ComponentModel;
using System.Text;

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

        // The label has room for only the start of a long one.
        var fullText = WrapForToolTip(image.Description ?? string.Empty);
        _toolTip.SetToolTip(_descriptionLabel, fullText);
        _toolTip.SetToolTip(_pictureBox, fullText);
        _toolTip.SetToolTip(_noPreviewLabel, fullText);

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

    /// <summary>Breaks text into lines, because a tooltip shows a long one as a single line across the screen.</summary>
    /// <param name="text">The text to break. Its own line breaks are kept.</param>
    /// <returns>The text with line breaks between words.</returns>
    internal static string WrapForToolTip(string text)
    {
        const int MaxLineLength = 70;
        var wrapped = new StringBuilder();
        var lineLength = 0;

        foreach (var word in text.ReplaceLineEndings("\n").Replace("\n", " \n ", StringComparison.Ordinal).Split(' '))
        {
            if (word == "\n" || (lineLength > 0 && lineLength + 1 + word.Length > MaxLineLength))
            {
                wrapped.Append(Environment.NewLine);
                lineLength = 0;
                if (word == "\n") { continue; }
            }

            if (lineLength > 0)
            {
                wrapped.Append(' ');
                lineLength++;
            }

            wrapped.Append(word);
            lineLength += word.Length;
        }

        return wrapped.ToString();
    }

    private void OnRemoveButtonClick(object? sender, EventArgs e) => RemoveRequested?.Invoke(this, EventArgs.Empty);
}
