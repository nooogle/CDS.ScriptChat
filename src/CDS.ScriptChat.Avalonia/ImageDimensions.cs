using System.Buffers.Binary;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Reads how many pixels an image has from its header, without decoding it. A file of a few
/// megabytes can hold a picture that needs gigabytes of memory to draw.
/// </summary>
internal static class ImageDimensions
{
    /// <summary>Counts an image's pixels.</summary>
    /// <param name="data">A PNG, JPEG, GIF or WebP file.</param>
    /// <returns>Width times height, or <see langword="null"/> when the header cannot be read.</returns>
    public static long? CountPixels(ReadOnlySpan<byte> data)
    {
        try
        {
            return data[0] switch
            {
                0x89 => (long)BinaryPrimitives.ReadUInt32BigEndian(data[16..]) * BinaryPrimitives.ReadUInt32BigEndian(data[20..]),
                (byte)'G' => (long)UInt16Little(data, 6) * UInt16Little(data, 8),
                (byte)'R' => CountWebP(data),
                0xFF => CountJpeg(data),
                _ => null,
            };
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            // Cut short.
            return null;
        }
    }

    private static long? CountWebP(ReadOnlySpan<byte> data)
    {
        // The first chunk says which of three layouts the file has. Its contents start at 20.
        var kind = data[12..16];
        if (kind.SequenceEqual("VP8 "u8))
        {
            return (long)(UInt16Little(data, 26) & 0x3FFF) * (UInt16Little(data, 28) & 0x3FFF);
        }

        if (kind.SequenceEqual("VP8L"u8))
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
            return (long)((bits & 0x3FFF) + 1) * (((bits >> 14) & 0x3FFF) + 1);
        }

        return kind.SequenceEqual("VP8X"u8) ? (long)(UInt24Little(data, 24) + 1) * (UInt24Little(data, 27) + 1) : null;
    }

    private static long? CountJpeg(ReadOnlySpan<byte> data)
    {
        // A run of segments, each a marker and a length. The size is in the "start of frame" one.
        var position = 2;
        while (true)
        {
            if (data[position] != 0xFF)
            {
                return null;
            }

            var marker = data[position + 1];
            if (marker == 0xFF)
            {
                // Padding between segments.
                position++;
                continue;
            }

            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return (long)UInt16Big(data, position + 5) * UInt16Big(data, position + 7);
            }

            position += 2 + UInt16Big(data, position + 2);
        }
    }

    private static int UInt16Little(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);

    private static int UInt16Big(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data[at..]);

    private static int UInt24Little(ReadOnlySpan<byte> data, int at) => UInt16Little(data, at) | (data[at + 2] << 16);
}
