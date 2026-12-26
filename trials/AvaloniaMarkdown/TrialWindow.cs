using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace AvaloniaMarkdownTrial;

/// <summary>The window for checking by hand. A clicked link is shown at the bottom, never opened.</summary>
internal sealed class TrialWindow : Window
{
    private readonly ContentControl _host = new();
    private readonly TextBlock _status = new() { Margin = new Thickness(10, 4), Text = "No link clicked yet." };

    public TrialWindow()
    {
        Title = "Avalonia Markdown trial";
        Width = 420;
        Height = 760;

        // Avalonia keeps the window's old background when the theme family is swapped, which would leave
        // white text on white after ticking Fluent2 and then Dark.
        ActualThemeVariantChanged += (_, _) => SetBackground();
        SetBackground();

        var bar = new WrapPanel { Margin = new Thickness(6) };
        bar.Children.Add(Toggle("Dark", on => Application.Current!.RequestedThemeVariant = on ? ThemeVariant.Dark : ThemeVariant.Light));
        bar.Children.Add(Toggle("Fluent2", TrialApp.UseFluent2));
        bar.Children.Add(Toggle("300 turns", on => Show(on ? 300 : SampleReplies.Conversation.Count)));

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(bar);
        root.Children.Add(_status);
        root.Children.Add(_host);
        Content = root;
        Show(SampleReplies.Conversation.Count);
    }

    private void SetBackground() => Background = ActualThemeVariant == ThemeVariant.Dark
        ? new SolidColorBrush(Color.Parse("#202020"))
        : Brushes.White;

    private void Show(int turns) => _host.Content = new TranscriptView(
        SampleReplies.Long(turns), virtualise: false, url => _status.Text = $"Clicked: {url}");

    private static CheckBox Toggle(string label, Action<bool> changed)
    {
        var box = new CheckBox { Content = label, Margin = new Thickness(4, 0) };
        box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
        return box;
    }
}
