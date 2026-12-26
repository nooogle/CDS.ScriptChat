using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace AvaloniaMarkdownTrial;

/// <summary>One item per turn, in a single scrolling list. Carries its own Markdown styles.</summary>
internal sealed class TranscriptView : UserControl
{
    public TranscriptView(IEnumerable<Turn> turns, bool virtualise, Action<string>? onLink = null)
    {
        Styles.AddRange(TrialApp.MarkdownStyles());
        var items = new ItemsControl
        {
            ItemsSource = turns,
            // A recycled container is cleared first, which asks for a template for null.
            ItemTemplate = new FuncDataTemplate<Turn>((turn, _) => turn is null ? null : BuildTurn(turn, onLink ?? (_ => { }))),
            ItemsPanel = new FuncTemplate<Panel?>(() => virtualise ? new VirtualizingStackPanel() : new StackPanel()),
            Margin = new Thickness(10),
        };
        Scroller = new ScrollViewer { Content = items };
        Content = Scroller;
    }

    public ScrollViewer Scroller { get; }

    private static Control BuildTurn(Turn turn, Action<string> onLink)
    {
        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 16) };
        panel.Children.Add(new TextBlock { Text = turn.Caption, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap });

        if (turn.Markdown is not null)
        {
            var viewer = SafeMarkdown.Create(onLink);
            viewer.Markdown = turn.Markdown;
            panel.Children.Add(viewer);
        }

        if (turn.Diff is not null) { panel.Children.Add(new DiffView(turn.Diff)); }

        return panel;
    }
}
