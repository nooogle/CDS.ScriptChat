using Avalonia.Data.Converters;

using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Turns the targets into the names in the script selector. Plain text, because type-to-find and
/// screen readers use an item's own text and not what its template draws.
/// </summary>
internal static class ScriptNames
{
    /// <summary>Gets the converter.</summary>
    public static FuncValueConverter<IReadOnlyList<ScriptChatTarget>?, IReadOnlyList<string>> FromTargets { get; } =
        new(targets => targets is null ? [] : [.. targets.Select(target => target.DisplayName)]);
}
