using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace CDS.ScriptChat.Core;

/// <summary>
/// An image to send with a message: PNG, JPEG, GIF or WebP bytes and their media type.
/// </summary>
/// <remarks>
/// <para>
/// The whole file is sent to the chosen provider, including anything stored in it besides the
/// picture, such as the place and time a photo was taken.
/// </para>
/// <para>
/// A class rather than a record, so that it has no generated <see cref="object.ToString"/> or
/// comparison by content (D17).
/// </para>
/// </remarks>
public sealed class ScriptChatImage
{
    private const string UnsupportedType = "Only PNG, JPEG, GIF and WebP images can be attached.";

    /// <summary>Initialises a new instance of the <see cref="ScriptChatImage"/> class.</summary>
    /// <param name="data">
    /// The encoded image, as it would be in a file. Copied, so that changing it afterwards cannot
    /// change what has been sent (D38).
    /// </param>
    /// <param name="mediaType">
    /// <c>image/png</c>, <c>image/jpeg</c>, <c>image/gif</c> or <c>image/webp</c>. It must match
    /// the bytes, because a provider refuses an image that is not what it says.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="mediaType"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The type is not supported or does not match the bytes, or there are none or more than
    /// <see cref="ScriptChatImageLimits.MaxBytesPerImage"/> of them.
    /// </exception>
    public ScriptChatImage(ReadOnlyMemory<byte> data, string mediaType)
    {
        ArgumentNullException.ThrowIfNull(mediaType);

        if (DescribeSizeProblem(data.Length) is { } problem)
        {
            throw new ArgumentException(problem, nameof(data));
        }

        var declared = mediaType.ToLowerInvariant() switch
        {
            "image/png" => "image/png",
            "image/jpeg" or "image/jpg" => "image/jpeg",
            "image/gif" => "image/gif",
            "image/webp" => "image/webp",
            _ => throw new ArgumentException(UnsupportedType, nameof(mediaType)),
        };

        if (DetectMediaType(data.Span) != declared)
        {
            throw new ArgumentException("The media type does not match the image's bytes.", nameof(mediaType));
        }

        Data = data.ToArray();
        MediaType = declared;
    }

    /// <summary>Gets the encoded image.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Gets the media type, such as <c>image/png</c>.</summary>
    public string MediaType { get; }

    /// <summary>
    /// Gets what the host tells the model about the image, or <see langword="null"/> for nothing.
    /// Trimmed, and <see langword="null"/> when blank.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Say what the pixels cannot show, above all the original size and pixel type of an image that
    /// was shrunk or converted. Otherwise the model works out sizes and thresholds from the copy.
    /// </para>
    /// <para>
    /// It is sent to the provider just before the image, and again with every later message. The user
    /// sees it beside the image. It is content, so it is never logged (D17).
    /// </para>
    /// </remarks>
    public string? Description
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Makes an image from bytes whose type is not known, such as a file's.</summary>
    /// <param name="data">The encoded image.</param>
    /// <param name="image">The image, when the bytes are one that can be sent.</param>
    /// <param name="problem">Otherwise, what to tell the user.</param>
    /// <returns>Whether <paramref name="image"/> was made.</returns>
    internal static bool TryCreate(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out ScriptChatImage? image,
        [NotNullWhen(false)] out string? problem)
    {
        image = null;
        problem = DescribeSizeProblem(data.Length);
        if (problem is not null)
        {
            return false;
        }

        if (DetectMediaType(data.Span) is not { } mediaType)
        {
            problem = UnsupportedType;
            return false;
        }

        image = new ScriptChatImage(data, mediaType);
        return true;
    }

    private static string? DescribeSizeProblem(int length)
    {
        if (length == 0)
        {
            return "The image is empty.";
        }

        return length > ScriptChatImageLimits.MaxBytesPerImage
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"An image can be at most {ScriptChatImageLimits.MaxBytesPerImage / 1_000_000.0} MB. Resize it, or save it as a JPEG.")
            : null;
    }

    /// <summary>Recognises the type from how the bytes start, because a file's name can be wrong.</summary>
    private static string? DetectMediaType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))
        {
            return "image/gif";
        }

        return data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8) ? "image/webp" : null;
    }
}
