using Markdig;
using MarkView.Avalonia;
using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;
using MarkView.Avalonia.Rendering.Blocks;
using MarkView.Avalonia.Rendering.Inlines;

namespace AvaloniaMarkdownTrial;

/// <summary>Builds viewers with the privacy policy a reply needs. Everything is set per viewer, never on
/// <see cref="MarkdownViewerDefaults"/>, which belongs to the host.</summary>
internal static class SafeMarkdown
{
    // DisableHtml shows raw HTML as text. MarkView's own default drops unknown tags, which would
    // silently eat the <int> from List<int> in prose.
    private static readonly MarkdownPipeline s_pipeline = new MarkdownPipelineBuilder()
        .UseAutoLinks()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough)
        .DisableHtml()
        .Build();

    public static MarkdownViewer Create(Action<string> onLink, bool wideTables = true)
    {
        var viewer = new MarkdownViewer
        {
            Pipeline = s_pipeline,
            UrlTransform = AllowOnlyWebLinks,
            ResourceResolver = RefusingResolver.Instance,
            WrapCodeBlockLines = true,
            IsImageSaveEnabled = false,
            IsImageZoomEnabled = false,
        };
        viewer.Extensions.Add(new PolicyExtension());
        if (wideTables) { viewer.Extensions.Add(new WideTableExtension()); }

        // Always handled here: MarkView's own fallback logs the URL if the launcher throws, and a URL
        // in a reply is content (D17).
        viewer.LinkClicked += (_, e) =>
        {
            e.Handled = true;
            onLink(e.Url);
        };
        return viewer;
    }

    private static string? AllowOnlyWebLinks(string url, MarkdownUrlKind kind) =>
        kind == MarkdownUrlKind.Link
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? url
            : null;

    /// <summary>Puts the policy back after the host's <see cref="MarkdownViewerDefaults.Extensions"/>, which
    /// run on every viewer and can replace the URL filter, the resolver and the renderers.</summary>
    private sealed class PolicyExtension : IMarkViewExtension
    {
        public void Register(AvaloniaRenderer renderer)
        {
            renderer.UrlTransform = AllowOnlyWebLinks;
            renderer.ResourceResolver = RefusingResolver.Instance;
            renderer.ImageLoaders.Clear();
            renderer.CodeHighlighter = null;

            // Renderers a host adds sit in front of MarkView's own. A FenceRendererExtension is the
            // exception: MarkView places it after every extension has run, so it cannot be removed here.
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

    /// <summary>Second barrier. It throws because returning null falls back to MarkView's own loading.</summary>
    private sealed class RefusingResolver : IResourceResolver
    {
        public static RefusingResolver Instance { get; } = new();

        public Task<Stream?> OpenAsync(Uri uri, CancellationToken cancellationToken = default) =>
            Task.FromException<Stream?>(new IOException("Replies may not load resources."));
    }
}
