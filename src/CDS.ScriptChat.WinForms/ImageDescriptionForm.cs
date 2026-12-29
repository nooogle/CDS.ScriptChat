using System.ComponentModel;

namespace CDS.ScriptChat.WinForms;

/// <summary>Shows everything the model is told about an image, as plain text that can be scrolled.</summary>
[ToolboxItem(false)]
internal sealed partial class ImageDescriptionForm : Form
{
    /// <summary>Initialises a new instance of the <see cref="ImageDescriptionForm"/> class.</summary>
    public ImageDescriptionForm()
    {
        InitializeComponent();
    }

    /// <summary>Sets the description to show.</summary>
    /// <param name="description">The description, exactly as it is sent.</param>
    public void ShowDescription(string description)
    {
        // A text box breaks lines only at CR LF, and stops at a null character, which would hide the rest.
        _descriptionTextBox.Text = description.ReplaceLineEndings("\r\n").Replace('\0', '\u2400');

        // Otherwise it would open with all of the text selected.
        _descriptionTextBox.Select(0, 0);
    }
}
