using System.Text.RegularExpressions;

using Avalonia;
using Avalonia.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Passes Avalonia's log entries on to another sink without anything that could be content.
/// </summary>
/// <remarks>
/// It lists what is safe rather than what is not, so a message added by a later Avalonia, or by
/// another library that logs through it, is hidden until someone has looked at it.
/// </remarks>
internal sealed partial class ContentFilteringLogSink(ILogSink inner) : ILogSink
{
    private const string BindingError = "An error occurred binding {Property} to {Expression}: {Message}";
    private const string BindingErrorAt = "An error occurred binding {Property} to {Expression} at {ExpressionErrorPoint}: {Message}";

    /// <inheritdoc />
    public bool IsEnabled(LogEventLevel level, string area) => area != LogArea.Property && inner.IsEnabled(level, area);

    /// <inheritdoc />
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
    {
        // Checked here as well as in IsEnabled, because nothing obliges a caller to ask first.
        if (area != LogArea.Property)
        {
            inner.Log(level, area, SafeSource(source), messageTemplate);
        }
    }

    /// <inheritdoc />
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (area == LogArea.Property)
        {
            return;
        }

        var isBindingError = area == LogArea.Binding && messageTemplate is BindingError or BindingErrorAt;
        var values = new object?[propertyValues.Length];
        for (var i = 0; i < values.Length; i++)
        {
            // Paths and property names come from the app's code, never from a conversation. The
            // message is last, and usually quotes the value that failed.
            values[i] = isBindingError && propertyValues[i] is string text
                && (i < values.Length - 1 || IsSafeBindingMessage(text))
                    ? text
                    : SafeValue(propertyValues[i]);
        }

        inner.Log(level, area, SafeSource(source), messageTemplate, values);
    }

    /// <summary>
    /// The two commonest binding mistakes, whose messages name only members and types. Without them
    /// the filter would make every binding in the host app hard to debug.
    /// </summary>
    private static bool IsSafeBindingMessage(string message) =>
        message == "Value is null." || MissingAccessorMessage().IsMatch(message);

    [GeneratedRegex(@"\ACould not find a matching property accessor for '\w+' on '[\w.+`\[\], =]+'\.\z")]
    private static partial Regex MissingAccessorMessage();

    private static object? SafeValue(object? value) => value switch
    {
        null => null,
        Type or AvaloniaProperty or TimeSpan or decimal => value,
        // Text typed one key at a time would otherwise get through.
        char => Hidden(value),
        Size or Point or Rect or Vector or Thickness or PixelSize or PixelPoint or PixelRect => value,
        _ when value.GetType() is { IsPrimitive: true } or { IsEnum: true } => value,
        _ => Hidden(value),
    };

    /// <summary>
    /// Sinks need the real control to show its name, and print anything else with
    /// <see cref="object.ToString"/>, which for a record prints everything in it.
    /// </summary>
    private static object? SafeSource(object? source) =>
        source is null or AvaloniaObject ? source : Hidden(source);

    private static string Hidden(object value) => $"<{value.GetType()}>";
}
