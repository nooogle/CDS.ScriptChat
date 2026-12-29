using Avalonia.Data.Converters;

namespace CDS.ScriptChat.Avalonia;

/// <summary>Prepares an image's description for the few lines beside its thumbnail.</summary>
internal static class DescriptionPreview
{
    /// <summary>
    /// Gets a converter that runs the lines together. A text block that is cut short adds an
    /// ellipsis only part way through a paragraph, so one cut at a line break would look complete.
    /// </summary>
    public static FuncValueConverter<string?, string?> OneParagraph { get; } = new(text => text?.ReplaceLineEndings(" "));
}
