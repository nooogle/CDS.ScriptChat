using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Markdig.Extensions.Tables;
using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;
using MarkView.Avalonia.Rendering.Blocks;

namespace AvaloniaMarkdownTrial;

/// <summary>Gives each table column a minimum width and scrolls the table sideways when the panel is
/// too narrow, instead of squeezing words apart (issue #42).</summary>
internal sealed class WideTableExtension : IMarkViewExtension
{
    private const double MinColumnWidth = 150;

    public void Register(AvaloniaRenderer renderer) => renderer.ReplaceOrAdd<TableRenderer>(new Renderer());

    private sealed class Renderer : AvaloniaObjectRenderer<Table>
    {
        private readonly TableRenderer _inner = new();

        protected override void Write(AvaloniaRenderer renderer, Table table)
        {
            var staging = new StackPanel();
            renderer.Push(staging);
            _inner.Write(renderer, table);
            renderer.Pop();

            var grid = (Grid)staging.Children[0];
            staging.Children.Clear();
            renderer.WriteBlock(new SidewaysPanel(grid, grid.ColumnDefinitions.Count * MinColumnWidth));
        }
    }

    /// <summary>A panel rather than a ScrollViewer because MarkView's text selection only looks for
    /// tables inside panels; in a ScrollViewer the table could be neither selected nor copied. Diffs use it
    /// too, because a ScrollViewer keeps a vertical swipe that is not perfectly straight.</summary>
    internal sealed class SidewaysPanel : Panel
    {
        private readonly Control _content;
        private readonly double? _fixedMinimum;
        private double _minimum;
        private readonly ScrollBar _bar = new() { Orientation = Orientation.Horizontal, AllowAutoHide = false, Visibility = ScrollBarVisibility.Auto };

        /// <param name="content">The control to scroll.</param>
        /// <param name="minimum">The narrowest the content may be, or null for its natural width.</param>
        public SidewaysPanel(Control content, double? minimum)
        {
            _content = content;
            _fixedMinimum = minimum;
            ClipToBounds = true;
            // Without a background the gaps in the table would not receive the wheel.
            Background = Brushes.Transparent;
            Children.Add(content);
            Children.Add(_bar);
            _bar.ValueChanged += (_, _) => InvalidateArrange();
        }

        protected override Size MeasureOverride(Size available)
        {
            if (_fixedMinimum is null) { _content.Measure(Size.Infinity); }
            _minimum = _fixedMinimum ?? _content.DesiredSize.Width;
            var width = double.IsInfinity(available.Width) ? _minimum : available.Width;
            var overflow = Math.Max(0, _minimum - width);
            _bar.Maximum = overflow;
            _bar.ViewportSize = width;
            _bar.SmallChange = 40;
            _bar.LargeChange = width;
            _bar.Measure(new Size(width, double.PositiveInfinity));
            _content.Measure(new Size(width + overflow, double.PositiveInfinity));
            return new Size(width, _content.DesiredSize.Height + _bar.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            var height = _content.DesiredSize.Height;
            _content.Arrange(new Rect(-_bar.Value, 0, Math.Max(final.Width, _minimum), height));
            _bar.Arrange(new Rect(0, height, final.Width, _bar.DesiredSize.Height));
            return final;
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            // A vertical trackpad swipe carries a little sideways movement, and must still reach the transcript.
            var mostlySideways = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y);
            var sideways = mostlySideways ? e.Delta.X : e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? e.Delta.Y : 0;
            if (sideways != 0 && _bar.IsVisible)
            {
                _bar.Value -= sideways * 50;
                e.Handled = true;
            }

            base.OnPointerWheelChanged(e);
        }
    }
}
