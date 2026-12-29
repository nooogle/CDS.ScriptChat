using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>One turn in the transcript: its caption, any images sent with it, the text, and a proposed edit's diff.</summary>
internal sealed partial class TranscriptEntryView : UserControl
{
    /// <summary>Initialises a new instance of the <see cref="TranscriptEntryView"/> class.</summary>
    public TranscriptEntryView()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // In code rather than XAML because every viewer has to come from the factory (D32).
        var text = (DataContext as ChatTranscriptEntry)?.Turn.Text;
        _replyHost.IsVisible = !string.IsNullOrWhiteSpace(text);
        _replyHost.Content = _replyHost.IsVisible ? ReplyViewerFactory.Create(text!, OnLink) : null;
    }

    private void OnLink(string url) => this.FindAncestorOfType<ScriptChatPanel>()?.OpenLink(url);

    private void OnOpenImageButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ScriptChatImage image })
        {
            this.FindAncestorOfType<ScriptChatPanel>()?.OpenImage(image);
        }
    }
}
