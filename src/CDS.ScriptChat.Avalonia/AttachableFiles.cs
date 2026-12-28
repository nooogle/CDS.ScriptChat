using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace CDS.ScriptChat.Avalonia;

/// <summary>Finds and opens the image files a user wants to attach.</summary>
internal static class AttachableFiles
{
    private static readonly FilePickerFileType s_images = new("Images")
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp"],
        MimeTypes = ["image/png", "image/jpeg", "image/gif", "image/webp"],
        AppleUniformTypeIdentifiers = ["public.png", "public.jpeg", "com.compuserve.gif", "org.webmproject.webp"],
    };

    /// <summary>Asks the user for image files.</summary>
    /// <param name="control">A control in the window that the dialogue belongs to.</param>
    /// <returns>The files chosen, or none.</returns>
    public static async Task<IReadOnlyList<IStorageItem>> PickAsync(Control control) =>
        TopLevel.GetTopLevel(control) is { } window
            ? await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Attach images",
                AllowMultiple = true,
                FileTypeFilter = [s_images],
            }).ConfigureAwait(true)
            : [];

    /// <summary>Opens a file for reading.</summary>
    /// <param name="item">What the user chose, pasted or dropped.</param>
    /// <returns>The file's contents.</returns>
    /// <exception cref="IOException"><paramref name="item"/> is a folder.</exception>
    public static Task<Stream> OpenAsync(IStorageItem item) =>
        item is IStorageFile file ? file.OpenReadAsync() : throw new IOException("It is a folder.");
}
