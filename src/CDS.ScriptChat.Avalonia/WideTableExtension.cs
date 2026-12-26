using Avalonia.Controls;

using Markdig.Extensions.Tables;

using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;
using MarkView.Avalonia.Rendering.Blocks;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Gives each table column a minimum width and scrolls the table sideways when the panel is too
/// narrow, instead of splitting words (issue #42).
/// </summary>
internal sealed class WideTableExtension : IMarkViewExtension
{
    private const double MinColumnWidth = 150;

    /// <inheritdoc />
    public void Register(AvaloniaRenderer renderer) => renderer.ReplaceOrAdd<TableRenderer>(new Renderer());

    private sealed class Renderer : AvaloniaObjectRenderer<Table>
    {
        private readonly TableRenderer _inner = new();

        protected override void Write(AvaloniaRenderer renderer, Table table)
        {
            // Drawn into a panel of our own first, because MarkView's renderer writes straight
            // into its parent.
            var staging = new StackPanel();
            renderer.Push(staging);
            _inner.Write(renderer, table);
            renderer.Pop();

            var grid = (Grid)staging.Children[0];
            staging.Children.Clear();
            renderer.WriteBlock(new SidewaysPanel
            {
                ScrolledContent = grid,
                MinContentWidth = grid.ColumnDefinitions.Count * MinColumnWidth,
            });
        }
    }
}
