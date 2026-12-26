using Avalonia;
using Avalonia.Controls;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// One block of a proposed edit. A control of its own rather than a Markdown fence, so that a
/// reply cannot imitate one (D32).
/// </summary>
internal sealed partial class DiffView : UserControl
{
    /// <summary>Defines the <see cref="Lines"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<ScriptDiffLine>?> LinesProperty =
        AvaloniaProperty.Register<DiffView, IReadOnlyList<ScriptDiffLine>?>(nameof(Lines));

    /// <summary>Defines the <see cref="DiffText"/> property.</summary>
    public static readonly DirectProperty<DiffView, string> DiffTextProperty =
        AvaloniaProperty.RegisterDirect<DiffView, string>(nameof(DiffText), view => view.DiffText);

    /// <summary>Initialises a new instance of the <see cref="DiffView"/> class.</summary>
    public DiffView()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the lines to show.</summary>
    public IReadOnlyList<ScriptDiffLine>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    /// <summary>Gets the whole block as text, each line with its marker.</summary>
    public string DiffText
    {
        get;
        private set => SetAndRaise(DiffTextProperty, ref field, value);
    } = string.Empty;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == LinesProperty)
        {
            DiffText = string.Join('\n', (Lines ?? []).Select(FormatLine));
        }
    }

    private static string FormatLine(ScriptDiffLine line)
    {
        var marker = line.Kind switch
        {
            ScriptDiffLineKind.Added => "+ ",
            ScriptDiffLineKind.Removed => "- ",
            _ => "  ",
        };

        // Core splits on every line ending .NET knows. Avalonia also breaks a line at a vertical
        // tab, which would put every colour below it against the wrong line.
        return marker + line.Text.Replace('\v', ' ');
    }
}
