using System.ComponentModel;
using System.Globalization;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// A label that wraps its text and ends it with an ellipsis when it does not all fit.
/// </summary>
/// <remarks>
/// <see cref="Label.AutoEllipsis"/> does this too, but adds a tooltip of its own that puts the
/// whole text on one line and cannot be scrolled.
/// </remarks>
[ToolboxItem(false)]
internal sealed class ClippedLabel : Label
{
    // More than there is ever room for. Windows cannot measure a text of tens of thousands of characters.
    private const int MaxDrawnLength = 1000;

    /// <summary>Initialises a new instance of the <see cref="ClippedLabel"/> class.</summary>
    public ClippedLabel()
    {
        // Otherwise the text is read back from Windows, which loses a very long one.
        SetStyle(ControlStyles.CacheText, true);
    }

    /// <summary>Gets the text as drawn: all of it, or as much as fits followed by an ellipsis.</summary>
    /// <remarks>
    /// Windows can add the ellipsis itself, but joins the lines after the cut with nothing between them.
    /// </remarks>
    internal string DrawnText
    {
        get
        {
            var start = Start;
            if (start.Length == Text.Length && Fits(Text)) { return Text; }

            // Cut only between whole characters as the user sees them.
            var cuts = StringInfo.ParseCombiningCharacters(start);
            var (fits, tooLong) = (0, cuts.Length);
            while (tooLong - fits > 1)
            {
                var middle = (fits + tooLong) / 2;
                if (Fits(CutAt(cuts[middle]))) { fits = middle; } else { tooLong = middle; }
            }

            return CutAt(cuts[fits]);

            string CutAt(int length) => string.Concat(start.AsSpan(0, length).TrimEnd(), "…");
        }
    }

    private TextFormatFlags Flags =>
        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl
        | (RightToLeft == RightToLeft.Yes ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : TextFormatFlags.Default);

    private string Start => Text[..Math.Min(Text.Length, MaxDrawnLength)];

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize)
    {
        if (MaximumSize.Width == 0 || MaximumSize.Height == 0) { return base.GetPreferredSize(proposedSize); }

        // The label's own way measures all of the text, which throws for a very long one.
        var wanted = TextRenderer.MeasureText(Start, Font, new Size(MaximumSize.Width, int.MaxValue), Flags);
        return new Size(Math.Min(wanted.Width, MaximumSize.Width), Math.Min(wanted.Height, MaximumSize.Height));
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(e.Graphics, DrawnText, Font, ClientRectangle, Enabled ? ForeColor : SystemColors.GrayText, Flags);

    private bool Fits(string text) =>
        TextRenderer.MeasureText(text, Font, new Size(ClientSize.Width, int.MaxValue), Flags).Height <= ClientSize.Height;
}
