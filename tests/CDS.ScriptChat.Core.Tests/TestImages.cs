namespace CDS.ScriptChat.Core.Tests;

/// <summary>Bytes that start as each supported image type does. Nothing here decodes them.</summary>
internal static class TestImages
{
    public static byte[] Png(int length = 32) => Padded(length, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);

    public static byte[] Jpeg(int length = 32) => Padded(length, 0xFF, 0xD8, 0xFF, 0xE0);

    public static byte[] Gif() => Padded(32, [.. "GIF89a"u8]);

    public static byte[] WebP() => Padded(32, [.. "RIFF"u8, 1, 2, 3, 4, .. "WEBP"u8]);

    public static byte[] Bmp() => Padded(32, [.. "BM"u8]);

    public static ScriptChatImage PngImage(int length = 32) => new(Png(length), "image/png");

    private static byte[] Padded(int length, params byte[] start)
    {
        var bytes = new byte[length];
        start.CopyTo(bytes, 0);
        return bytes;
    }
}
