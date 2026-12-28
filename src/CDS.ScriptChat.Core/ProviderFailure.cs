using System.ClientModel;
using System.Net;

using Anthropic.Exceptions;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Reduces a failed provider call to what may be shown and what may be logged.
/// </summary>
/// <remarks>
/// A provider rejecting a key can quote part of it in the error, and both SDKs put that text in
/// the exception's message (D3, D34). So the message is not shown for that failure, and the
/// exception is never logged for any.
/// </remarks>
internal static class ProviderFailure
{
    /// <summary>What the user is told when the provider does not accept the key.</summary>
    public const string KeyRejected = "The provider rejected the API key.";

    private static readonly string[] s_keyWords = ["api key", "api-key", "api_key", "apikey"];

    /// <summary>Gets what to tell the user.</summary>
    /// <param name="exception">What the call threw.</param>
    /// <returns>The provider's own message, unless it is about the key.</returns>
    public static string Describe(Exception exception) => StatusCodeOf(exception) switch
    {
        (int)HttpStatusCode.Unauthorized => KeyRejected,

        // Not every provider answers a bad key with 401.
        not 0 when s_keyWords.Any(word => exception.Message.Contains(word, StringComparison.OrdinalIgnoreCase)) => KeyRejected,
        _ => exception.Message,
    };

    /// <summary>Gets what to tell the user about a message that failed.</summary>
    /// <param name="exception">What the call threw.</param>
    /// <param name="hadImages">Whether images were attached to that message.</param>
    /// <returns>
    /// As <see cref="Describe"/>, and when the provider refused a message with images, that they
    /// may be the reason. Providers word that differently, and not all of them say which of their
    /// models read images, so it is offered as a possibility beside the provider's own message.
    /// </returns>
    public static string DescribeTurn(Exception exception, bool hadImages)
    {
        var message = Describe(exception);

        return hadImages && message != KeyRejected && StatusCodeOf(exception) == (int)HttpStatusCode.BadRequest
            ? $"{message}\n\nThis message had images attached. The chosen model may not be able to read images, or may not accept one of these."
            : message;
    }

    /// <summary>Gets the HTTP status the provider answered with, or 0 if it did not answer.</summary>
    /// <param name="exception">What the call threw.</param>
    /// <returns>The status code, or 0.</returns>
    public static int StatusCodeOf(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var status = current switch
            {
                AnthropicApiException anthropic => (int)anthropic.StatusCode,
                ClientResultException openAI => openAI.Status,
                HttpRequestException http => (int?)http.StatusCode ?? 0,
                _ => 0,
            };

            if (status != 0)
            {
                return status;
            }
        }

        return 0;
    }
}
