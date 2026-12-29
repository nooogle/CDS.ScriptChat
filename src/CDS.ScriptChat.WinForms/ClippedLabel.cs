using System.ComponentModel;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// A label that wraps its text and ends it with an ellipsis when it does not all fit.
/// </summary>
/// <remarks>
/// <see cref="Label.AutoEllipsis"/> does this too, but adds a tooltip of its own that puts the
/// whole text on one line.
/// </remarks>
[ToolboxItem(false)]
internal sealed class ClippedLabel : Label
{
    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            ClientRectangle,
            ForeColor,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
}
