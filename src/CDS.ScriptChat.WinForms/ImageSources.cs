using System.Drawing.Imaging;

namespace CDS.ScriptChat.WinForms;

/// <summary>Finds and opens the images a user wants to attach.</summary>
internal static class ImageSources
{
    /// <summary>Gives what opens each file.</summary>
    /// <param name="paths">The files the user chose or pasted.</param>
    /// <returns>One for each path, in order.</returns>
    public static IReadOnlyList<Func<Task<Stream>>> FromFiles(IEnumerable<string> paths) =>
        [.. paths.Select(path => (Func<Task<Stream>>)(() => OpenAsync(path)))];

    /// <summary>Gives what opens each image being pasted, or nothing when the paste is for the text box.</summary>
    /// <param name="read">Reads the clipboard.</param>
    /// <returns>What opens each image.</returns>
    /// <remarks>
    /// Files come first, because an app can put a copied file's name beside it as text. Then text,
    /// because spreadsheets put a picture of the copied cells beside it.
    /// </remarks>
    public static IReadOnlyList<Func<Task<Stream>>> FromClipboard(Func<IDataObject?> read)
    {
        try
        {
            if (read() is not { } data)
            {
                return [];
            }

            if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
            {
                return FromFiles(paths);
            }

            var hasText = data.GetDataPresent(DataFormats.UnicodeText)
                && data.GetData(DataFormats.UnicodeText) is string { Length: > 0 };

            return !hasText && data.GetDataPresent(DataFormats.Bitmap) ? [() => EncodeAsync(data)] : [];
        }
        catch (Exception)
        {
            // Another app can have the clipboard locked. Nobody has asked for an image yet, so the
            // text box gets its chance as if there were none.
            return [];
        }
    }

    /// <summary>Opens a file away from the UI thread, because one on a lost network share may take a long time.</summary>
    private static Task<Stream> OpenAsync(string path) => Task.Run<Stream>(() =>
        Directory.Exists(path)
            ? throw new IOException("It is a folder.")
            : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 4096, useAsync: true));

    /// <summary>Encodes a bitmap that has no file, such as a screenshot, as a PNG.</summary>
    private static async Task<Stream> EncodeAsync(IDataObject data)
    {
        // Copied, and the original not disposed, because it is the host's own object when this app
        // is the one that put it on the clipboard. On this thread, because both belong to it.
        var original = ReadBitmap(data) ?? throw new IOException("It is no longer there.");
        using var bitmap = new Bitmap(original);
        var png = new MemoryStream();
        await Task.Run(() => bitmap.Save(png, ImageFormat.Png)).ConfigureAwait(false);
        png.Position = 0;
        return png;
    }

    /// <summary>
    /// Asks for the bitmap by type, because for one from another app the untyped method gives
    /// nothing, even though it says that there is one.
    /// </summary>
    private static Image? ReadBitmap(IDataObject data) =>
        data is ITypedDataObject typed && typed.TryGetData(DataFormats.Bitmap, out Bitmap? bitmap)
            ? bitmap
            : data.GetData(DataFormats.Bitmap) as Image;
}
