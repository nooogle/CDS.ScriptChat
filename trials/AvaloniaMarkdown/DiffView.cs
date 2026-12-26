using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using CDS.ScriptChat.Core;

namespace AvaloniaMarkdownTrial;

/// <summary>Draws one diff block as its own control, so a reply can never imitate one with Markdown.</summary>
internal sealed class DiffView : Border
{
    private static readonly FontFamily s_font = new("Cascadia Code, SF Mono, Menlo, Consolas, monospace");

    public DiffView(IEnumerable<ScriptDiffLine> lines)
    {
        var rows = new StackPanel { Margin = new Thickness(0, 4, 0, 14) };
        foreach (var line in lines)
        {
            var (marker, key) = line.Kind switch
            {
                ScriptDiffLineKind.Added => ("+ ", "DiffAdded"),
                ScriptDiffLineKind.Removed => ("- ", "DiffRemoved"),
                _ => ("  ", "DiffUnchanged"),
            };
            var row = new Border
            {
                Padding = new Thickness(8, 1),
                Child = new SelectableTextBlock { Text = marker + line.Text, FontFamily = s_font, FontSize = 12.5 },
            };
            row.Bind(BackgroundProperty, row.GetResourceObservable(key));
            rows.Children.Add(row);
        }

        Resources.ThemeDictionaries[ThemeVariant.Light] = Palette("#DFF5E2", "#FFE2E2");
        Resources.ThemeDictionaries[ThemeVariant.Dark] = Palette("#1E4429", "#5A2327");
        BorderBrush = new SolidColorBrush(Color.Parse("#60808080"));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        ClipToBounds = true;
        Child = new ScrollViewer
        {
            Content = rows,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }

    private static ResourceDictionary Palette(string added, string removed) => new()
    {
        ["DiffAdded"] = new SolidColorBrush(Color.Parse(added)),
        ["DiffRemoved"] = new SolidColorBrush(Color.Parse(removed)),
        ["DiffUnchanged"] = Brushes.Transparent,
    };
}
