using System.Drawing.Imaging;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.WinForms.Tests;

/// <summary>Real pictures, which unlike Core's test images can be drawn.</summary>
internal static class Pictures
{
    public static byte[] Encode(int width, int height, ImageFormat format)
    {
        using var bitmap = Bitmap(width, height);
        using var stream = new MemoryStream();
        bitmap.Save(stream, format);
        return stream.ToArray();
    }

    public static Bitmap Bitmap(int width, int height)
    {
        var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Orange);
        return bitmap;
    }

    public static ScriptChatImage Image(int width, int height, string? description = null) =>
        new(Encode(width, height, ImageFormat.Png), "image/png") { Description = description };
}
