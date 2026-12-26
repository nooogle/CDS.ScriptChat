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

    /// <summary>Opens a link. Throws whatever the operating system reports if it cannot start.</summary>
    /// <param name="url">A link that <see cref="IsWebLink"/> accepts.</param>
    /// <returns>Zero if the link was opened, or the exit code of the command that could not.</returns>
    public static async Task<int> OpenAsync(string url)
    {
        // The escaped form, so that nothing in a reply can be read as a further argument.
        var address = new Uri(url, UriKind.Absolute).AbsoluteUri;

        if (OperatingSystem.IsWindows())
        {
            using var shell = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            return 0;
        }

        return await RunSilentlyAsync(OperatingSystem.IsMacOS() ? "open" : "xdg-open", address).ConfigureAwait(false);
    }

    /// <summary>Runs a command with its output thrown away, and waits for it.</summary>
    /// <remarks>
    /// These commands report a failure in words that include the address, on output the app may be
    /// keeping in a log (D17). A shell discards it, rather than us reading it through a pipe,
    /// because on Linux the browser itself can inherit that pipe and outlive this app. The address
    /// is passed as an argument and never becomes part of the script.
    /// </remarks>
    /// <param name="command">The command to run.</param>
    /// <param name="argument">Its one argument.</param>
    /// <returns>The exit code.</returns>
    internal static async Task<int> RunSilentlyAsync(string command, string argument)
    {
        using var process = Process.Start(new ProcessStartInfo(
            "/bin/sh",
            ["-c", "exec \"$0\" \"$1\" >/dev/null 2>&1", command, argument]))!;
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }
}
