using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Every log message the core library emits, as compile-time generated
/// <see cref="LoggerMessage"/> methods.
/// </summary>
/// <remarks>
/// <para>
/// Keeping them in one place fixes the event IDs and the message templates, so a log file can be
/// filtered by ID rather than by matching on prose. IDs are banded by area: 1000–1099 session,
/// 1100–1199 client factory, 1200–1299 orientation resolution, 2000–2099 the chat controller,
/// 2100–2199 the settings controller, 2200–2299 key storage.
/// </para>
/// <para>
/// <b>No content-bearing message exists here, at any level (D16, D17).</b> Prompt text, response
/// text, proposed scripts, edit summaries, symbol names and signatures, and the orientation blurb are never
/// logged — not at <see cref="LogLevel.Trace"/>, not anywhere. Earlier this library logged that
/// content at Trace, on the theory that a host which never enabled Trace was safe; D17 rejects
/// that theory, because Trace can be re-enabled by anything sharing the same logging pipeline —
/// a host misconfiguration, or another library reconfiguring the same provider — with no code
/// change on this library's part. There is now nothing left for that to re-enable: every message
/// here carries only structure — lengths, counts, timings, event IDs, and error types and codes.
/// <see cref="ScriptChatSession"/> additionally wraps every <see cref="ILoggerFactory"/> it's
/// given in <see cref="TraceSuppressingLoggerFactory"/>, so <see cref="LogLevel.Trace"/> is
/// unreachable even for <c>Microsoft.Extensions.AI</c>'s own function-invocation and chat-client
/// logging, which is not defined in this file and not something this file's discipline alone
/// could constrain.
/// </para>
/// <para>
/// API keys are never logged at any level (D3).
/// </para>
/// </remarks>
internal static partial class ScriptChatLog
{
    [LoggerMessage(
        EventId = 1000,
        EventName = "SessionCreated",
        Level = LogLevel.Information,
        Message = "Session created. Tools={ToolCount}")]
    public static partial void SessionCreated(this ILogger logger, int toolCount);

    [LoggerMessage(
        EventId = 1001,
        EventName = "SystemPromptBuilt",
        Level = LogLevel.Debug,
        Message = "System prompt built. Length={PromptLength} HasOrientation={HasOrientation}")]
    public static partial void SystemPromptBuilt(this ILogger logger, int promptLength, bool hasOrientation);

    [LoggerMessage(
        EventId = 1010,
        EventName = "TurnStarted",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} started. UserMessageLength={UserMessageLength} ScriptLength={ScriptLength} HistoryMessages={HistoryMessages}")]
    public static partial void TurnStarted(
        this ILogger logger,
        int turnIndex,
        int userMessageLength,
        int scriptLength,
        int historyMessages);

    [LoggerMessage(
        EventId = 1012,
        EventName = "TurnCompleted",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} completed in {ElapsedMs}ms. ProposedEdit={ProposedEdit} SymbolLookups={SymbolLookups} ResponseMessages={ResponseMessages} FinishReason={FinishReason} InputTokens={InputTokens} OutputTokens={OutputTokens}")]
    public static partial void TurnCompleted(
        this ILogger logger,
        int turnIndex,
        long elapsedMs,
        bool proposedEdit,
        int symbolLookups,
        int responseMessages,
        string? finishReason,
        long? inputTokens,
        long? outputTokens);

    [LoggerMessage(
        EventId = 1014,
        EventName = "TurnFailed",
        Level = LogLevel.Error,
        Message = "Turn {TurnIndex} failed after {ElapsedMs}ms. ErrorType={ErrorType} StatusCode={StatusCode}")]
    public static partial void TurnFailed(this ILogger logger, int turnIndex, long elapsedMs, string errorType, int statusCode);

    [LoggerMessage(
        EventId = 1015,
        EventName = "TurnCancelled",
        Level = LogLevel.Warning,
        Message = "Turn {TurnIndex} cancelled after {ElapsedMs}ms.")]
    public static partial void TurnCancelled(this ILogger logger, int turnIndex, long elapsedMs);

    [LoggerMessage(
        EventId = 1016,
        EventName = "TurnRejectedAsOverlapping",
        Level = LogLevel.Warning,
        Message = "A turn was requested while turn {TurnIndex} was still in flight, and was rejected.")]
    public static partial void TurnRejectedAsOverlapping(this ILogger logger, int turnIndex);

    [LoggerMessage(
        EventId = 1017,
        EventName = "TurnImages",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} carries images. Images={ImageCount} ImageBytes={ImageBytes}")]
    public static partial void TurnImages(this ILogger logger, int turnIndex, int imageCount, long imageBytes);

    [LoggerMessage(
        EventId = 1020,
        EventName = "SymbolLookupRequested",
        Level = LogLevel.Information,
        Message = "lookup_symbol requested. NameLength={NameLength} HasContainingType={HasContainingType}")]
    public static partial void SymbolLookupRequested(this ILogger logger, int nameLength, bool hasContainingType);

    [LoggerMessage(
        EventId = 1021,
        EventName = "SymbolLookupResolved",
        Level = LogLevel.Information,
        Message = "lookup_symbol resolved in {ElapsedMs}ms. Overloads={OverloadCount}")]
    public static partial void SymbolLookupResolved(this ILogger logger, long elapsedMs, int overloadCount);

    [LoggerMessage(
        EventId = 1022,
        EventName = "SymbolLookupNotFound",
        Level = LogLevel.Information,
        Message = "lookup_symbol found nothing in {ElapsedMs}ms.")]
    public static partial void SymbolLookupNotFound(this ILogger logger, long elapsedMs);

    [LoggerMessage(
        EventId = 1030,
        EventName = "EditProposed",
        Level = LogLevel.Information,
        Message = "propose_script_edit called. ScriptLength={ScriptLength} SummaryLength={SummaryLength} ReplacesEarlierProposal={ReplacesEarlierProposal}")]
    public static partial void EditProposed(
        this ILogger logger,
        int scriptLength,
        int summaryLength,
        bool replacesEarlierProposal);

    [LoggerMessage(
        EventId = 1032,
        EventName = "EditDispositionRecorded",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} edit disposition recorded as {Disposition}.")]
    public static partial void EditDispositionRecorded(
        this ILogger logger,
        int turnIndex,
        EditDisposition disposition);

    [LoggerMessage(
        EventId = 1034,
        EventName = "PatchProposed",
        Level = LogLevel.Information,
        Message = "propose_script_patch called. Hunks={HunkCount} SummaryLength={SummaryLength} ReplacesEarlierProposal={ReplacesEarlierProposal}")]
    public static partial void PatchProposed(
        this ILogger logger,
        int hunkCount,
        int summaryLength,
        bool replacesEarlierProposal);

    [LoggerMessage(
        EventId = 1035,
        EventName = "PatchProposalRejected",
        Level = LogLevel.Information,
        Message = "propose_script_patch rejected: hunk {HunkNumber} of {HunkCount} did not apply to the current script.")]
    public static partial void PatchProposalRejected(this ILogger logger, int hunkNumber, int hunkCount);

    [LoggerMessage(
        EventId = 1040,
        EventName = "SessionReset",
        Level = LogLevel.Information,
        Message = "Session reset. TurnsDiscarded={TurnsDiscarded} MessagesDiscarded={MessagesDiscarded}")]
    public static partial void SessionReset(this ILogger logger, int turnsDiscarded, int messagesDiscarded);

    [LoggerMessage(
        EventId = 1100,
        EventName = "ClientCreating",
        Level = LogLevel.Information,
        Message = "Creating a chat client. Provider={Provider} Model={ModelId} MaxOutputTokens={MaxOutputTokens} ApiKeyLength={ApiKeyLength}")]
    public static partial void ClientCreating(
        this ILogger logger,
        ScriptChatProvider provider,
        string modelId,
        int maxOutputTokens,
        int apiKeyLength);

    [LoggerMessage(
        EventId = 1101,
        EventName = "ClientCreated",
        Level = LogLevel.Information,
        Message = "Chat client created. Provider={Provider} Model={ModelId}")]
    public static partial void ClientCreated(this ILogger logger, ScriptChatProvider provider, string modelId);

    [LoggerMessage(
        EventId = 1102,
        EventName = "ClientOptionsRejected",
        Level = LogLevel.Warning,
        Message = "Chat client options rejected: {Reason}")]
    public static partial void ClientOptionsRejected(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = 1200,
        EventName = "OrientationResolvedFromFile",
        Level = LogLevel.Information,
        Message = "Orientation blurb read from {Path}. Length={BlurbLength}")]
    public static partial void OrientationResolvedFromFile(this ILogger logger, string path, int blurbLength);

    [LoggerMessage(
        EventId = 1201,
        EventName = "OrientationResolvedFromHostContext",
        Level = LogLevel.Information,
        Message = "Orientation blurb taken from the host context, no file at {Path}. Length={BlurbLength}")]
    public static partial void OrientationResolvedFromHostContext(this ILogger logger, string path, int blurbLength);

    [LoggerMessage(
        EventId = 1202,
        EventName = "OrientationNotResolved",
        Level = LogLevel.Warning,
        Message = "No orientation blurb: no file at {Path} and the host context supplied none. The model will work without host-specific orientation.")]
    public static partial void OrientationNotResolved(this ILogger logger, string path);

    [LoggerMessage(
        EventId = 2000,
        EventName = "PanelConfigured",
        Level = LogLevel.Information,
        Message = "Chat panel configured. Provider={Provider} Model={ModelId}")]
    public static partial void PanelConfigured(this ILogger logger, ScriptChatProvider provider, string modelId);

    [LoggerMessage(
        EventId = 2001,
        EventName = "PanelConfigurationFailed",
        Level = LogLevel.Error,
        Message = "Configuring the chat panel for {Provider} failed; the panel is now unavailable. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void PanelConfigurationFailed(
        this ILogger logger,
        ScriptChatProvider provider,
        string errorType,
        int errorCode);

    [LoggerMessage(
        EventId = 2002,
        EventName = "SessionAttached",
        Level = LogLevel.Information,
        Message = "Session attached. ExistingTurns={ExistingTurns} HasScriptProvider={HasScriptProvider} HasScriptSetter={HasScriptSetter}")]
    public static partial void SessionAttached(
        this ILogger logger,
        int existingTurns,
        bool hasScriptProvider,
        bool hasScriptSetter);

    [LoggerMessage(
        EventId = 2003,
        EventName = "SessionDetached",
        Level = LogLevel.Information,
        Message = "Session detached; the panel is inert.")]
    public static partial void SessionDetached(this ILogger logger);

    [LoggerMessage(
        EventId = 2004,
        EventName = "PanelUnavailable",
        Level = LogLevel.Information,
        Message = "Chat panel marked unavailable. ReasonLength={ReasonLength}")]
    public static partial void PanelUnavailable(this ILogger logger, int reasonLength);

    [LoggerMessage(
        EventId = 2010,
        EventName = "SendRequested",
        Level = LogLevel.Information,
        Message = "Send requested. MessageLength={MessageLength} ScriptLength={ScriptLength}")]
    public static partial void SendRequested(this ILogger logger, int messageLength, int scriptLength);

    [LoggerMessage(
        EventId = 2011,
        EventName = "SendIgnored",
        Level = LogLevel.Debug,
        Message = "Send ignored: {Reason}")]
    public static partial void SendIgnored(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = 2012,
        EventName = "SendCompleted",
        Level = LogLevel.Information,
        Message = "Send completed in {ElapsedMs}ms. ProposedEdit={ProposedEdit} SymbolLookups={SymbolLookups}")]
    public static partial void SendCompleted(
        this ILogger logger,
        long elapsedMs,
        bool proposedEdit,
        int symbolLookups);

    [LoggerMessage(
        EventId = 2013,
        EventName = "SendFailed",
        Level = LogLevel.Error,
        Message = "Send failed after {ElapsedMs}ms; the failure was shown in the transcript. ErrorType={ErrorType} StatusCode={StatusCode}")]
    public static partial void SendFailed(this ILogger logger, long elapsedMs, string errorType, int statusCode);

    [LoggerMessage(
        EventId = 2014,
        EventName = "ImageAttached",
        Level = LogLevel.Information,
        Message = "Image attached. MediaType={MediaType} ByteLength={ByteLength} Attached={AttachedCount}")]
    public static partial void ImageAttached(this ILogger logger, string mediaType, int byteLength, int attachedCount);

    [LoggerMessage(
        EventId = 2015,
        EventName = "ImageRefused",
        Level = LogLevel.Warning,
        Message = "An image was not attached: it is empty, too large, of an unsupported type, or more than the conversation can hold. ByteLength={ByteLength} Attached={AttachedCount}")]
    public static partial void ImageRefused(this ILogger logger, int byteLength, int attachedCount);

    [LoggerMessage(
        EventId = 2016,
        EventName = "ImageReadFailed",
        Level = LogLevel.Warning,
        Message = "An image could not be read, so it was not attached. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void ImageReadFailed(this ILogger logger, string errorType, int errorCode);

    [LoggerMessage(
        EventId = 2020,
        EventName = "EditAccepted",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} edit accepted and applied. ScriptLength={ScriptLength}")]
    public static partial void EditAccepted(this ILogger logger, int turnIndex, int scriptLength);

    [LoggerMessage(
        EventId = 2021,
        EventName = "EditRejected",
        Level = LogLevel.Information,
        Message = "Turn {TurnIndex} edit rejected.")]
    public static partial void EditRejected(this ILogger logger, int turnIndex);

    [LoggerMessage(
        EventId = 2022,
        EventName = "EditApplyFailed",
        Level = LogLevel.Error,
        Message = "Applying turn {TurnIndex}'s accepted edit to the host editor failed; the proposal stays pending. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void EditApplyFailed(this ILogger logger, int turnIndex, string errorType, int errorCode);

    [LoggerMessage(
        EventId = 2023,
        EventName = "EditApplyHadNoSetter",
        Level = LogLevel.Warning,
        Message = "An edit was accepted but no ScriptTextSetter is configured, so nothing was applied.")]
    public static partial void EditApplyHadNoSetter(this ILogger logger);

    [LoggerMessage(
        EventId = 2024,
        EventName = "EditActionIgnored",
        Level = LogLevel.Debug,
        Message = "An accept or reject was ignored: the turn is no longer pending review.")]
    public static partial void EditActionIgnored(this ILogger logger);

    [LoggerMessage(
        EventId = 2100,
        EventName = "ProviderSelectionChanged",
        Level = LogLevel.Information,
        Message = "Provider selection changed to {Provider}. Model={ModelId} HasStoredKey={HasStoredKey}")]
    public static partial void ProviderSelectionChanged(
        this ILogger logger,
        ScriptChatProvider provider,
        string modelId,
        bool hasStoredKey);

    [LoggerMessage(
        EventId = 2101,
        EventName = "ConfigurationApplied",
        Level = LogLevel.Information,
        Message = "Configuration applied. Provider={Provider} Model={ModelId} ApiKeyLength={ApiKeyLength}")]
    public static partial void ConfigurationApplied(
        this ILogger logger,
        ScriptChatProvider provider,
        string modelId,
        int apiKeyLength);

    [LoggerMessage(
        EventId = 2102,
        EventName = "ConfigurationIncomplete",
        Level = LogLevel.Warning,
        Message = "Configuration is incomplete and was not applied: {Reason}")]
    public static partial void ConfigurationIncomplete(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = 2110,
        EventName = "ConnectionTestStarted",
        Level = LogLevel.Information,
        Message = "Testing the {Provider} connection with model {ModelId}.")]
    public static partial void ConnectionTestStarted(
        this ILogger logger,
        ScriptChatProvider provider,
        string modelId);

    [LoggerMessage(
        EventId = 2111,
        EventName = "ConnectionTestSucceeded",
        Level = LogLevel.Information,
        Message = "Connection test succeeded in {ElapsedMs}ms. Provider={Provider} ReplyLength={ReplyLength}")]
    public static partial void ConnectionTestSucceeded(
        this ILogger logger,
        long elapsedMs,
        ScriptChatProvider provider,
        int replyLength);

    [LoggerMessage(
        EventId = 2112,
        EventName = "ConnectionTestFailed",
        Level = LogLevel.Error,
        Message = "Connection test failed after {ElapsedMs}ms. Provider={Provider} ErrorType={ErrorType} StatusCode={StatusCode}")]
    public static partial void ConnectionTestFailed(
        this ILogger logger,
        long elapsedMs,
        ScriptChatProvider provider,
        string errorType,
        int statusCode);

    [LoggerMessage(
        EventId = 2120,
        EventName = "ModelListFetched",
        Level = LogLevel.Information,
        Message = "Fetched the {Provider} model list in {ElapsedMs}ms. ModelCount={ModelCount}")]
    public static partial void ModelListFetched(
        this ILogger logger,
        ScriptChatProvider provider,
        long elapsedMs,
        int modelCount);

    [LoggerMessage(
        EventId = 2121,
        EventName = "ModelListFetchFailed",
        Level = LogLevel.Warning,
        Message = "Could not fetch the {Provider} model list after {ElapsedMs}ms; keeping the built-in list. ErrorType={ErrorType} StatusCode={StatusCode}")]
    public static partial void ModelListFetchFailed(
        this ILogger logger,
        ScriptChatProvider provider,
        long elapsedMs,
        string errorType,
        int statusCode);

    [LoggerMessage(
        EventId = 2200,
        EventName = "ApiKeyLoaded",
        Level = LogLevel.Information,
        Message = "Stored API key loaded for {Provider}. Length={ApiKeyLength}")]
    public static partial void ApiKeyLoaded(this ILogger logger, ScriptChatProvider provider, int apiKeyLength);

    [LoggerMessage(
        EventId = 2201,
        EventName = "ApiKeyNotStored",
        Level = LogLevel.Information,
        Message = "No API key stored for {Provider} at {Path}.")]
    public static partial void ApiKeyNotStored(this ILogger logger, ScriptChatProvider provider, string path);

    [LoggerMessage(
        EventId = 2202,
        EventName = "ApiKeyUndecryptable",
        Level = LogLevel.Warning,
        Message = "The stored {Provider} key at {Path} could not be decrypted — written by a different Windows user, restored from another machine, or corrupt. Treating it as absent.")]
    public static partial void ApiKeyUndecryptable(this ILogger logger, ScriptChatProvider provider, string path);

    [LoggerMessage(
        EventId = 2203,
        EventName = "ApiKeySaved",
        Level = LogLevel.Information,
        Message = "API key stored for {Provider} at {Path}. Length={ApiKeyLength}")]
    public static partial void ApiKeySaved(
        this ILogger logger,
        ScriptChatProvider provider,
        string path,
        int apiKeyLength);

    [LoggerMessage(
        EventId = 2204,
        EventName = "ApiKeyCleared",
        Level = LogLevel.Information,
        Message = "Stored API key removed for {Provider}. Existed={Existed}")]
    public static partial void ApiKeyCleared(this ILogger logger, ScriptChatProvider provider, bool existed);

    [LoggerMessage(
        EventId = 2205,
        EventName = "ApiKeyStoreFailed",
        Level = LogLevel.Error,
        Message = "The API key store failed while trying to {Operation} the {Provider} key. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void ApiKeyStoreFailed(
        this ILogger logger,
        string operation,
        ScriptChatProvider provider,
        string errorType,
        int errorCode);

    [LoggerMessage(
        EventId = 2206,
        EventName = "PreferenceNotSaved",
        Level = LogLevel.Warning,
        Message = "The chosen provider and model could not be saved; they apply to this session only. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void PreferenceNotSaved(this ILogger logger, string errorType, int errorCode);

    [LoggerMessage(
        EventId = 2207,
        EventName = "KeychainFailed",
        Level = LogLevel.Warning,
        Message = "Keychain would not {Operation} the {Provider} key. Status={Status}")]
    public static partial void KeychainFailed(this ILogger logger, string operation, ScriptChatProvider provider, int status);

    [LoggerMessage(
        EventId = 2208,
        EventName = "KeychainItemUnreadable",
        Level = LogLevel.Warning,
        Message = "The {Provider} Keychain item is not a valid key. ByteLength={ByteLength}")]
    public static partial void KeychainItemUnreadable(this ILogger logger, ScriptChatProvider provider, int byteLength);

    [LoggerMessage(
        EventId = 2209,
        EventName = "PreferenceNotLoaded",
        Level = LogLevel.Warning,
        Message = "The remembered provider and model could not be loaded; starting with the default. ErrorType={ErrorType} ErrorCode={ErrorCode}")]
    public static partial void PreferenceNotLoaded(this ILogger logger, string errorType, int errorCode);
}
