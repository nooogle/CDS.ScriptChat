using System.Buffers.Binary;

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

    public static ScriptChatImage Image(int width, int height) => Image(width, height, null);

    public static ScriptChatImage Image(int width, int height, string? description) =>
        new(Png(width, height), "image/png") { Description = description };

    /// <summary>Gets an 8 by 8 PNG with a palette: red, green, blue and yellow quarters.</summary>
    public static byte[] PalettePng { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAMAAADz0U65AAAADFBMVEXIHloKtDwURtzwyAAMNzgCAAAAGElEQVR42mNgAAJGIGDAw2ACAmYgwMMAAAkIAGFReZkIAAAAAElFTkSuQmCC");

    /// <summary>A PNG whose header, and nothing else, says that it has 900 megapixels.</summary>
    public static byte[] HugePng()
    {
        var huge = Png(30, 20);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(16), 30_000);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(20), 30_000);
        return huge;
    }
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
