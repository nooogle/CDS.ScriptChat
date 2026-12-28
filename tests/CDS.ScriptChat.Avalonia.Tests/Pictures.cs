using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Real pictures, which unlike Core's test images can be drawn.</summary>
internal static class Pictures
{
    public static byte[] Png(int width, int height) => Encode(width, height, new PngBitmapEncoderOptions());

    public static byte[] Jpeg(int width, int height) => Encode(width, height, new JpegBitmapEncoderOptions());

    private static byte[] Encode(int width, int height, BitmapEncoderOptions options)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Orange, new Rect(0, 0, width, height));
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, options);
        return stream.ToArray();
    }

    public static ScriptChatImage Image(int width, int height) => new(Png(width, height), "image/png");
}

/// <summary>A folder of this test's own, deleted afterwards.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("CDS.ScriptChat.Tests.");

    public async Task<IStorageFile> AddAsync(TopLevel window, string name, byte[] contents)
    {
        var path = Path.Combine(_folder.FullName, name);
        await File.WriteAllBytesAsync(path, contents);
        return await window.StorageProvider.TryGetFileFromPathAsync(path)
            ?? throw new FileNotFoundException("The headless platform did not find the file.", path);
    }

    public void Dispose() => _folder.Delete(recursive: true);
}
