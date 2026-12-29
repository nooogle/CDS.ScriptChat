using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace CDS.ScriptChat.Avalonia;

/// <summary>Opens the panels' own windows.</summary>
internal static class ChildWindow
{
    /// <summary>
    /// Shows a window over the one a control is in, and modal to it. If the control is not in an
    /// Avalonia window, such as when it is embedded in another kind of app, the window stands alone.
    /// </summary>
    /// <param name="window">The window to show.</param>
    /// <param name="opener">The control whose window and theme it takes.</param>
    public static void Show(Window window, Control opener)
    {
        // The host may have given just this part of its window a theme of its own.
        var theme = window.Bind(
            ThemeVariantScope.RequestedThemeVariantProperty,
            opener.GetObservable(ThemeVariantScope.ActualThemeVariantProperty));
        window.Closed += (_, _) => theme.Dispose();

        if (TopLevel.GetTopLevel(opener) is Window owner)
        {
            _ = window.ShowDialog(owner);
        }
        else
        {
            window.Show();
        }
    }
}
