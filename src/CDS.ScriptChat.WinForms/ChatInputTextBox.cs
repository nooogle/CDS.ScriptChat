using System.ComponentModel;

namespace CDS.ScriptChat.WinForms;

/// <summary>The input box, which lets the panel take an image that is pasted into it.</summary>
/// <remarks>
/// Every way of pasting reaches a text box as one message: Ctrl+V, Shift+Insert and the
/// right-click menu. Handling keys instead would miss the menu.
/// </remarks>
[ToolboxItem(false)]
[DesignerCategory("Code")]
internal sealed class ChatInputTextBox : TextBox
{
    private const int WmPaste = 0x0302;

    /// <summary>Raised before a paste. Cancelling it leaves the text as it is.</summary>
    public event CancelEventHandler? Pasting;

    /// <inheritdoc />
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmPaste)
        {
            var e = new CancelEventArgs();
            Pasting?.Invoke(this, e);
            if (e.Cancel) { return; }
        }

        base.WndProc(ref m);
    }
}
