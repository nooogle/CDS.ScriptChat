using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// The window <see cref="ScriptChatHostPanel"/> shows its settings in. One is made each time and
/// cleared when it closes, so that no key is left in a control nobody can see.
/// </summary>
internal sealed partial class ScriptChatSettingsWindow : Window
{
    private bool _isClosed;

    /// <summary>Initialises a new instance of the <see cref="ScriptChatSettingsWindow"/> class.</summary>
    public ScriptChatSettingsWindow()
    {
        InitializeComponent();
    }

    /// <summary>Gets the settings themselves.</summary>
    public ScriptChatSettingsPanel Settings => _settingsPanel;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Hiding the owner hides this too, without closing it or ever showing it again. Closed a
        // moment later, because the owner is still part way through hiding its windows.
        if (change.Property == IsVisibleProperty && !change.GetNewValue<bool>() && !_isClosed)
        {
            _settingsPanel.Dispose();
            Dispatcher.UIThread.Post(Close);
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        _settingsPanel.Dispose();
        base.OnClosed(e);
    }

    private void OnCloseButtonClick(object? sender, RoutedEventArgs e) => Close();
}
