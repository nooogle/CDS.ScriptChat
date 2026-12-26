using Markdig;
using Markdig.Extensions.EmphasisExtras;

using MarkView.Avalonia;
using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;
using MarkView.Avalonia.Rendering.Blocks;
using MarkView.Avalonia.Rendering.Inlines;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// The only place a Markdown viewer is created, so that every one has the privacy settings a reply
/// needs (D32).
/// </summary>
/// <remarks>
/// MarkView's own defaults fetch remote images. Everything is set on the viewer, never on
/// <see cref="MarkdownViewerDefaults"/>, which belongs to the host.
/// </remarks>
internal static class ReplyViewerFactory
{
    // DisableHtml shows raw HTML as text. MarkView's default drops unknown tags, which would
    // silently eat the <int> from List<int> in prose.
    private static readonly MarkdownPipeline s_pipeline = new MarkdownPipelineBuilder()
        .UseAutoLinks()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .DisableHtml()
        .Build();

    /// <summary>Creates a viewer for one turn.</summary>
    /// <param name="markdown">The text to show.</param>
    /// <param name="onLink">Called with the address when the user clicks a link.</param>
    /// <returns>The viewer.</returns>
    public static MarkdownViewer Create(string markdown, Action<string> onLink)
    {
        var viewer = new MarkdownViewer
        {
            Pipeline = s_pipeline,
            UrlTransform = KeepOnlyWebLinks,
            ResourceResolver = RefusingResolver.Instance,
            WrapCodeBlockLines = true,
            IsImageSaveEnabled = false,
            IsImageZoomEnabled = false,
        };
        viewer.Extensions.Add(new PolicyExtension());
        viewer.Extensions.Add(new WideTableExtension());

        // Always marked as handled: MarkView would otherwise open the link itself, and log the URL
        // if that failed.
        viewer.LinkClicked += (_, e) =>
        {
            e.Handled = true;

            if (LinkOpener.IsWebLink(e.Url))
            {
                onLink(e.Url);
            }
        };

        // Last, so that nothing is ever drawn without the settings above.
        viewer.Markdown = markdown;
        return viewer;
    }

    private static string? KeepOnlyWebLinks(string url, MarkdownUrlKind kind) =>
        kind == MarkdownUrlKind.Link && LinkOpener.IsWebLink(url) ? url : null;

    /// <summary>
    /// Puts the settings back after the host's <see cref="MarkdownViewerDefaults.Extensions"/>,
    /// which run on every viewer in the app and can replace all of them.
    /// </summary>
    private sealed class PolicyExtension : IMarkViewExtension
    {
        public void Register(AvaloniaRenderer renderer)
        {
            renderer.UrlTransform = KeepOnlyWebLinks;
            renderer.ResourceResolver = RefusingResolver.Instance;
            renderer.ImageLoaders.Clear();
            renderer.CodeHighlighter = null;

            // A host's FenceRendererExtension is not caught by this: MarkView adds it after every
            // extension has run, and offers no way to remove it (issue #82).
            foreach (var added in renderer.ObjectRenderers.Where(r => !IsBuiltIn(r.GetType())).ToList())
            {
                renderer.ObjectRenderers.Remove(added);
            }

            renderer.ReplaceOrAdd<LinkInlineRenderer>(new LinkInlineRenderer());
            renderer.ReplaceOrAdd<AutolinkInlineRenderer>(new AutolinkInlineRenderer());
            renderer.ReplaceOrAdd<CodeBlockRenderer>(new CodeBlockRenderer());
        }

        private static bool IsBuiltIn(Type type) => type.Assembly == typeof(MarkdownViewer).Assembly;
    }

    /// <summary>
    /// The second barrier. It throws because returning <see langword="null"/> falls back to
    /// MarkView's own loading.
    /// </summary>
    private sealed class RefusingResolver : IResourceResolver
    {
        public static RefusingResolver Instance { get; } = new();

        public Task<Stream?> OpenAsync(Uri uri, CancellationToken cancellationToken = default) =>
            Task.FromException<Stream?>(new IOException("Replies may not load resources."));
    }
}
