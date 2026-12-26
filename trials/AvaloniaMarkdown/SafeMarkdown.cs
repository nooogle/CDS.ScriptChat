using Markdig;
using MarkView.Avalonia;
using MarkView.Avalonia.Extensions;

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

    /// <summary>Second barrier. It throws because returning null falls back to MarkView's own loading.</summary>
    private sealed class RefusingResolver : IResourceResolver
    {
        public static RefusingResolver Instance { get; } = new();

        public Task<Stream?> OpenAsync(Uri uri, CancellationToken cancellationToken = default) =>
            Task.FromException<Stream?>(new IOException("Replies may not load resources."));
    }
}
