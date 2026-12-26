using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Scrolls its content sideways when it does not fit, and leaves vertical scrolling to the
/// transcript.
/// </summary>
/// <remarks>
/// A panel rather than a <see cref="ScrollViewer"/> for two reasons: MarkView's text selection only
/// looks for tables inside panels, so in a scroll viewer one could be neither selected nor copied;
/// and a scroll viewer keeps a vertical swipe that is not perfectly straight.
/// </remarks>
internal sealed class SidewaysPanel : Panel
{
    private const double PixelsPerWheelStep = 50;

    private readonly ScrollBar _bar = new()
    {
        Orientation = Orientation.Horizontal,
        AllowAutoHide = false,
        Visibility = ScrollBarVisibility.Auto,
        SmallChange = 40,
    };

    private double _contentWidth;

    /// <summary>Initialises a new instance of the <see cref="SidewaysPanel"/> class.</summary>
    public SidewaysPanel()
    {
        ClipToBounds = true;
        // Without a background the gaps between the content would not receive the wheel.
        Background = Brushes.Transparent;
        Children.Add(_bar);
        _bar.ValueChanged += (_, _) => InvalidateArrange();
    }

    /// <summary>Gets or sets the control to scroll.</summary>
    public Control? ScrolledContent
    {
        get;
        set
        {
            if (field is not null) { Children.Remove(field); }

            field = value;

            if (value is not null) { Children.Insert(0, value); }
        }
    }

    /// <summary>
    /// Gets or sets the narrowest the content may be, or <see langword="null"/> for the width it
    /// asks for.
    /// </summary>
    public double? MinContentWidth { get; set; }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (ScrolledContent is null)
        {
            return default;
        }

        if (MinContentWidth is null) { ScrolledContent.Measure(Size.Infinity); }

        _contentWidth = MinContentWidth ?? ScrolledContent.DesiredSize.Width;
        var width = double.IsInfinity(availableSize.Width) ? _contentWidth : availableSize.Width;
        var overflow = Math.Max(0, _contentWidth - width);

        _bar.Maximum = overflow;
        _bar.ViewportSize = width;
        _bar.LargeChange = width;
        _bar.Measure(new Size(width, double.PositiveInfinity));
        ScrolledContent.Measure(new Size(width + overflow, double.PositiveInfinity));
        return new Size(width, ScrolledContent.DesiredSize.Height + _bar.DesiredSize.Height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (ScrolledContent is null)
        {
            return finalSize;
        }

        var height = ScrolledContent.DesiredSize.Height;
        ScrolledContent.Arrange(new Rect(-_bar.Value, 0, Math.Max(finalSize.Width, _contentWidth), height));
        _bar.Arrange(new Rect(0, height, finalSize.Width, _bar.DesiredSize.Height));
        return finalSize;
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        // A vertical trackpad swipe carries a little sideways movement, and must still reach the
        // transcript.
        var mostlySideways = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y);
        var sideways = mostlySideways ? e.Delta.X
            : e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? e.Delta.Y
            : 0;

        if (sideways != 0 && _bar.IsVisible)
        {
            _bar.Value -= sideways * PixelsPerWheelStep;
            e.Handled = true;
        }

        base.OnPointerWheelChanged(e);
    }
}
