using System.Diagnostics;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Opens links from replies in the user's browser. Avalonia's own launcher is not used because it
/// logs the URL when it fails (D32).
/// </summary>
internal static class LinkOpener
{
    /// <summary>Whether a link may be kept in a reply at all.</summary>
    /// <param name="url">The link as the reply gave it.</param>
    /// <returns><see langword="true"/> for an absolute <c>http</c> or <c>https</c> address.</returns>
    public static bool IsWebLink(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>Opens a link. Throws whatever the operating system reports if it cannot.</summary>
    /// <param name="url">A link that <see cref="IsWebLink"/> accepts.</param>
    public static void Open(string url)
    {
        // The escaped form, so that nothing in a reply can be read as a further argument.
        var address = new Uri(url, UriKind.Absolute).AbsoluteUri;

        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(address) { UseShellExecute = true }
            : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [address]);

        using var process = Process.Start(start);
    }
}
