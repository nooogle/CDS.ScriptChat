using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDS.ScriptChat.Core;

/// <summary>
/// Everything a chat panel does apart from drawing it: sending, accepting and rejecting edits,
/// prompt recall, the transcript and the status line. Each UI package puts a thin view over one
/// of these (D28).
/// </summary>
/// <remarks>
/// <para>
/// Call it from the UI thread only. Unlike the rest of this library its awaits deliberately
/// resume on the caller's <see cref="SynchronizationContext"/>, because every event it raises
/// lands on a control.
/// </para>
/// <para>
/// It never touches an editor directly. It reads the script through
/// <see cref="ScriptTextProvider"/> and writes an accepted edit through
/// <see cref="ScriptTextSetter"/> (D15).
/// </para>
/// </remarks>
public sealed class ScriptChatController : INotifyPropertyChanged, IDisposable
{
    private const string NoScriptSourceStatus = "No script source configured.";

    private const string WaitingForImageStatus = "An image is still being read. Send again in a moment.";
    private const string AwaitingDecisionStatus = "Accept or reject the edit to continue.";

    private readonly ObservableCollection<ChatTranscriptEntry> _transcript = [];
    private readonly ObservableCollection<ScriptChatImage> _attachments = [];
    private readonly PromptRecall _recall = new();
    private ScriptChatSession? _session;
    private ILoggerFactory? _loggerFactory;
    private ILogger _logger = NullLogger.Instance;
    private Func<string>? _scriptTextProvider;
    private Func<ScriptChatImage?>? _hostImageProvider;
    private string _inputText = string.Empty;
    private string _statusText = "Not configured.";

    /// <summary>
    /// Index into <see cref="ScriptChatSession.Turns"/> of the one proposal awaiting a decision,
    /// or <see langword="null"/> when there is none.
    /// </summary>
    /// <remarks>
    /// Only one proposal can be pending at a time — sending is refused while this is set, so a
    /// proposal can never be silently superseded or buried by later chat before the user decides
    /// on it (D5, D18).
    /// </remarks>
    private int? _pendingTurnIndex;

    /// <summary>
    /// The chat client created by <see cref="Configure"/>, which this controller owns and must
    /// dispose. Null when the session came from <see cref="AttachSession"/>, where the caller
    /// keeps ownership.
    /// </summary>
    private IChatClient? _ownedChatClient;

    /// <summary>
    /// How many calls are looking for or reading images that are to go with the next message. No
    /// message is sent until there are none.
    /// </summary>
    private int _imageReads;

    /// <summary>Initialises a new instance of the <see cref="ScriptChatController"/> class.</summary>
    public ScriptChatController()
    {
        Transcript = new ReadOnlyObservableCollection<ChatTranscriptEntry>(_transcript);
        Attachments = new ReadOnlyObservableCollection<ScriptChatImage>(_attachments);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Raised after an accepted edit has been handed to <see cref="ScriptTextSetter"/>, so the
    /// host can react — refocus the editor, mark the document dirty, and so on.
    /// </summary>
    public event EventHandler<ScriptEditAcceptedEventArgs>? EditAccepted;

    /// <summary>
    /// Gets or sets the callback that returns the script currently open in the host's editor.
    /// Called once per turn, so the model always sees the live buffer.
    /// </summary>
    public Func<string>? ScriptTextProvider
    {
        get => _scriptTextProvider;
        set
        {
            _scriptTextProvider = value;

            if (IsReady && StatusText == NoScriptSourceStatus)
            {
                StatusText = IdleStatusText;
            }

            RaiseStateChanged();
        }
    }

    /// <summary>
    /// Gets or sets the callback that replaces the script in the host's editor. Invoked only
    /// when the user accepts a proposed edit — never automatically (D5).
    /// </summary>
    /// <remarks>
    /// Leaving this unset makes proposals review-only: the diff is still shown, but
    /// <see cref="AcceptEdit"/> reports that no editor is wired up rather than silently doing
    /// nothing.
    /// </remarks>
    public Action<string>? ScriptTextSetter { get; set; }

    /// <summary>
    /// Gets or sets the callback that returns the image the host is showing, or
    /// <see langword="null"/> from it when there is none at the moment. Leaving this unset means
    /// the host has no image to offer.
    /// </summary>
    /// <remarks>
    /// Called only when the user asks for that image, and the user sees it before it is sent.
    /// </remarks>
    public Func<ScriptChatImage?>? HostImageProvider
    {
        get => _hostImageProvider;
        set
        {
            _hostImageProvider = value;
            OnPropertyChanged(nameof(HostImageProvider));
            OnPropertyChanged(nameof(CanAttachHostImage));
        }
    }

    /// <summary>
    /// Gets or sets how long to wait for an image, because no message can be sent meanwhile. A
    /// file on a network share that has gone away may never answer.
    /// </summary>
    internal TimeSpan ImageReadTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets a value indicating whether the host can offer an image.</summary>
    public bool CanAttachHostImage => HostImageProvider is not null;

    /// <summary>
    /// Gets or sets the factory the controller logs through. <see langword="null"/> — the
    /// default — disables logging.
    /// </summary>
    /// <remarks>
    /// Also used for the sessions and clients <see cref="Configure"/> builds, so setting this one
    /// property instruments the whole chain. No prompt, script, response, or API key content is
    /// ever logged, at any level (D3, D16, D17).
    /// </remarks>
    public ILoggerFactory? LoggerFactory
    {
        get => _loggerFactory;
        set
        {
            _loggerFactory = value;
            _logger = value?.CreateLogger(typeof(ScriptChatController)) ?? NullLogger.Instance;
        }
    }

    /// <summary>
    /// Gets or sets what the status line says whenever the panel is idle and ready, or
    /// <see langword="null"/> for a plain <c>Ready.</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="Configure"/> sets this to <c>Ready · {provider} · {model}</c>, so the provider
    /// stays on screen after a turn finishes or another conversation is attached. While an edit is
    /// waiting to be accepted or rejected, the status line says so instead.
    /// </remarks>
    public string? ReadyStatus { get; set; }

    /// <summary>
    /// Gets or sets what is in the input box. A view writes every edit here, and when this
    /// changes to something it is not already showing, shows it with the caret at the end.
    /// </summary>
    [AllowNull]
    public string InputText
    {
        get => _inputText;
        set => SetField(ref _inputText, value ?? string.Empty);
    }

    /// <summary>Gets the status line.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    /// <summary>
    /// Gets the conversation as it should be drawn, oldest first. Deciding on an edit replaces
    /// that turn's entry, and attaching another conversation resets the collection.
    /// </summary>
    public ReadOnlyObservableCollection<ChatTranscriptEntry> Transcript { get; }

    /// <summary>
    /// Gets the images that will go with the next message. Like <see cref="InputText"/>, they stay
    /// when another conversation is attached.
    /// </summary>
    public ReadOnlyObservableCollection<ScriptChatImage> Attachments { get; }

    /// <summary>Gets a value indicating whether there is a conversation and a script to talk about.</summary>
    public bool IsReady => _session is not null && ScriptTextProvider is not null;

    /// <summary>Gets a value indicating whether a turn is in flight.</summary>
    public bool IsSending { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the input box and send button should be enabled: ready,
    /// with no turn in flight and no proposal awaiting a decision.
    /// </summary>
    public bool CanSend => IsReady && !IsSending && _pendingTurnIndex is null;

    /// <summary>Gets a value indicating whether a proposed edit is waiting to be accepted or rejected.</summary>
    public bool CanDecide => _pendingTurnIndex is not null;

    /// <summary>What the status line says when nothing is happening.</summary>
    private string IdleStatusText => _pendingTurnIndex is null ? ReadyStatus ?? "Ready." : AwaitingDecisionStatus;

    /// <summary>
    /// Builds a client and a fresh session from a provider configuration, and attaches it.
    /// </summary>
    /// <param name="clientOptions">The provider, key, and model to use.</param>
    /// <param name="sessionOptions">
    /// Symbol lookup and orientation blurb for the new session, or <see langword="null"/> for
    /// defaults.
    /// </param>
    /// <remarks>
    /// <para>
    /// The conversation starts fresh, because history is not carried across providers (D10).
    /// A configuration that cannot produce a client leaves the panel unavailable with the
    /// reason shown, rather than throwing at the caller.
    /// </para>
    /// <para>
    /// The session inherits <see cref="LoggerFactory"/> unless <paramref name="sessionOptions"/>
    /// names one of its own.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void Configure(ScriptChatClientOptions clientOptions, ScriptChatSessionOptions? sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(clientOptions);

        var options = sessionOptions ?? new ScriptChatSessionOptions();
        options = options with { LoggerFactory = options.LoggerFactory ?? _loggerFactory };

        IChatClient client;
        try
        {
            client = ScriptChatClientFactory.Create(clientOptions, options.LoggerFactory);
        }
        catch (Exception ex)
        {
            _logger.PanelConfigurationFailed(clientOptions.Provider, ex.GetType().Name, ex.HResult);
            SetUnavailable(ex.Message);
            return;
        }

        // Set before attaching, so the session's own status line already carries the provider
        // rather than being corrected a moment later.
        ReadyStatus = DescribeReady(clientOptions);
        AttachSession(new ScriptChatSession(client, options));

        // Only replace the owned client once the new one is in use, so a failure above leaves
        // the previous configuration working.
        var previous = _ownedChatClient;
        _ownedChatClient = client;
        previous?.Dispose();

        _logger.PanelConfigured(clientOptions.Provider, clientOptions.ModelId);
    }

    /// <summary>
    /// Attaches the conversation to drive, replacing whatever was shown before.
    /// </summary>
    /// <param name="session">
    /// The session to drive, or <see langword="null"/> to detach — which is how the panel is
    /// left when no API key is configured.
    /// </param>
    /// <remarks>
    /// The caller keeps ownership of the session's chat client. Use <see cref="Configure"/> to
    /// have the controller build and own one instead.
    /// </remarks>
    public void AttachSession(ScriptChatSession? session)
    {
        _session = session;

        InputText = _recall.Abandon(InputText);
        _transcript.Clear();
        _pendingTurnIndex = null;

        if (session is null)
        {
            StatusText = "Not configured.";
            _logger.SessionDetached();
        }
        else
        {
            var turns = session.Turns;
            for (var i = 0; i < turns.Count; i++)
            {
                _transcript.Add(ChatTranscriptEntry.ForTurn(turns[i], session.GetScriptBaseline(i)));

                if (turns[i].Disposition == EditDisposition.PendingReview)
                {
                    // A session can arrive with a proposal from before it was attached here; if
                    // more than one is somehow still pending, the most recent is the one to
                    // decide on — the rest are stale by definition.
                    _pendingTurnIndex = i;
                }
            }

            StatusText = ScriptTextProvider is null ? NoScriptSourceStatus : IdleStatusText;

            _logger.SessionAttached(
                turns.Count,
                ScriptTextProvider is not null,
                ScriptTextSetter is not null);
        }

        RaiseStateChanged();
    }

    /// <summary>
    /// Shows the panel as unavailable — used when no API key is configured, so the feature
    /// reads as switched off rather than broken.
    /// </summary>
    /// <param name="reason">A short explanation to show the user.</param>
    public void SetUnavailable(string reason)
    {
        // Cleared, so a provider named by an earlier Configure cannot reappear on the status line
        // of some later session that has nothing to do with it.
        ReadyStatus = null;
        AttachSession(null);
        StatusText = reason;
        _logger.PanelUnavailable(reason?.Length ?? 0);
    }

    /// <summary>Removes every entry from the transcript, leaving the conversation itself alone.</summary>
    public void ClearTranscript()
    {
        _transcript.Clear();
        _pendingTurnIndex = null;

        if (StatusText == AwaitingDecisionStatus)
        {
            StatusText = IdleStatusText;
        }

        RaiseStateChanged();
    }

    /// <summary>
    /// Replaces <see cref="InputText"/> with an earlier or later prompt from this conversation;
    /// past the newest one, whatever the user had typed comes back.
    /// </summary>
    /// <param name="direction">Which way to step.</param>
    /// <returns>
    /// <see langword="true"/> if the text was replaced; <see langword="false"/> if the key that
    /// asked should keep its normal meaning.
    /// </returns>
    /// <remarks>
    /// The view decides whether a key press is a recall at all: only an unmodified Up or Down, and
    /// only with the caret on the first or last line as displayed, so the arrow keys still move
    /// around inside a longer prompt.
    /// </remarks>
    public bool RecallPrompt(PromptRecallDirection direction)
    {
        if (_session is null || IsSending)
        {
            return false;
        }

        if (_recall.Step(direction, _session.Turns, InputText) is not { } text)
        {
            return false;
        }

        InputText = text;
        return true;
    }

    /// <summary>
    /// Adds an image to go with the next message. If the conversation cannot hold it, says why on
    /// the status line.
    /// </summary>
    /// <param name="image">The image to add.</param>
    /// <returns><see langword="true"/> if it was added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
    public bool AttachImage(ScriptChatImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        ScriptChatImage[] wanted = [.. _attachments, image];
        var excess = _session is null
            ? ScriptChatImageLimits.DescribeExcess(wanted.Length, wanted.Sum(each => (long)each.Data.Length))
            : _session.DescribeImageExcess(wanted);

        if (excess is not null)
        {
            RefuseImage(excess, image.Data.Length);
            return false;
        }

        _attachments.Add(image);
        _logger.ImageAttached(image.MediaType, image.Data.Length, _attachments.Count);

        // Takes away the reason an earlier image was refused, but not what a turn is doing.
        if (IsReady && !IsSending)
        {
            StatusText = IdleStatusText;
        }

        return true;
    }

    /// <summary>
    /// Reads an image, such as a file the user chose, and adds it to go with the next message. Its
    /// type is worked out from its bytes. If it cannot be read or sent, or takes more than 30
    /// seconds, says why on the status line.
    /// </summary>
    /// <param name="open">Opens the image. The stream is disposed once it has been read.</param>
    /// <returns><see langword="true"/> if it was added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="open"/> is <see langword="null"/>.</exception>
    public async Task<bool> AttachImageAsync(Func<Task<Stream>> open) =>
        await AttachImagesAsync([open ?? throw new ArgumentNullException(nameof(open))]).ConfigureAwait(true) == 1;

    /// <summary>Reads one image and adds it.</summary>
    /// <returns>Whether it was added, and whether it was given up on because it took too long.</returns>
    private async Task<(bool Added, bool TimedOut)> ReadAndAttachAsync(Func<Task<Stream>> open)
    {
        ReadOnlyMemory<byte> data;
        try
        {
            data = await WithinTimeoutAsync(async () =>
            {
                using var stream = await open().ConfigureAwait(true);
                return await ReadUpToLimitAsync(stream).ConfigureAwait(true);
            }).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            ReportUnreadableImage(ex);
            return (false, ex is TimeoutException);
        }

        if (!ScriptChatImage.TryCreate(data, out var image, out var problem))
        {
            RefuseImage(problem, data.Length);
            return (false, false);
        }

        return (AttachImage(image), false);
    }

    /// <summary>Waits for something, but not for ever. If it finishes later, that is ignored.</summary>
    private async Task<T> WithinTimeoutAsync<T>(Func<Task<T>> start)
    {
        var work = start();
        try
        {
            return await work.WaitAsync(ImageReadTimeout).ConfigureAwait(true);
        }
        catch (TimeoutException) when (!work.IsCompleted)
        {
            // Looked at if it fails later, so that the host is not told of an unobserved exception
            // whose message can hold a file's name.
            _ = work.ContinueWith(
                late => _ = late.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            throw new TimeoutException("It took too long.");
        }
    }

    private void ReportUnreadableImage(Exception exception)
    {
        // Not logged itself, because its message can hold a file's name.
        _logger.ImageReadFailed(exception.GetType().Name, exception.HResult);
        StatusText = $"The image could not be read: {exception.Message}";
    }

    /// <summary>Notes that an image read has ended, and stops asking the user to wait for it.</summary>
    private void EndImageRead()
    {
        _imageReads--;
        if (_imageReads == 0 && StatusText == WaitingForImageStatus)
        {
            StatusText = IdleStatusText;
        }
    }

    /// <summary>
    /// Looks for images, such as on the clipboard, and adds those it finds, as
    /// <see cref="AttachImagesAsync"/> does. No message can be sent while it is looking, so one
    /// cannot go without an image the user has just pasted.
    /// </summary>
    /// <param name="find">
    /// Gives what opens each image, or nothing when there are none. Given up on after 30 seconds.
    /// </param>
    /// <returns>How many were added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="find"/> is <see langword="null"/>.</exception>
    public async Task<int> FindAndAttachImagesAsync(Func<Task<IEnumerable<Func<Task<Stream>>>>> find)
    {
        ArgumentNullException.ThrowIfNull(find);

        _imageReads++;
        try
        {
            IEnumerable<Func<Task<Stream>>> sources;
            try
            {
                sources = await WithinTimeoutAsync(find).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                ReportUnreadableImage(ex);
                return 0;
            }

            return await AttachImagesAsync(sources).ConfigureAwait(true);
        }
        finally
        {
            EndImageRead();
        }
    }

    /// <summary>
    /// Reads several images and adds those it can. If any cannot be added, the status line still
    /// says so and why when the others have been. After one that takes too long, the rest are not tried.
    /// </summary>
    /// <param name="sources">What opens each image, as for <see cref="AttachImageAsync"/>.</param>
    /// <returns>How many were added.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sources"/> is <see langword="null"/>.</exception>
    public async Task<int> AttachImagesAsync(IEnumerable<Func<Task<Stream>>> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var added = 0;
        var refused = 0;
        var firstReason = string.Empty;
        var timedOut = false;

        // Held across all of them, so that a message cannot go with only the first few.
        _imageReads++;
        try
        {
            foreach (var open in sources)
            {
                var wasAdded = false;
                if (!timedOut)
                {
                    (wasAdded, timedOut) = await ReadAndAttachAsync(open).ConfigureAwait(true);
                }

                if (wasAdded)
                {
                    added++;
                }
                else if (refused++ == 0)
                {
                    firstReason = StatusText;
                }
            }
        }
        finally
        {
            EndImageRead();
        }

        if (refused > 0)
        {
            StatusText = added + refused == 1 ? firstReason : $"Not attached: {refused} of {added + refused}. {firstReason}";
        }

        return added;
    }

    /// <summary>
    /// Adds the image from <see cref="HostImageProvider"/> to go with the next message. If there is
    /// none, says so on the status line.
    /// </summary>
    /// <returns><see langword="true"/> if it was added.</returns>
    public bool AttachHostImage()
    {
        ScriptChatImage? image;
        try
        {
            image = HostImageProvider?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.ImageReadFailed(ex.GetType().Name, ex.HResult);
            StatusText = $"The image could not be read: {ex.Message}";
            return false;
        }

        if (image is null)
        {
            StatusText = "There is no image to attach at the moment.";
            return false;
        }

        return AttachImage(image);
    }

    /// <summary>Takes an image out of <see cref="Attachments"/>, so that it is not sent.</summary>
    /// <param name="image">The image to remove. Ignored if it is not attached.</param>
    public void RemoveAttachment(ScriptChatImage image) => _attachments.Remove(image);

    /// <summary>
    /// Sends <see cref="InputText"/> and <see cref="Attachments"/> as the next turn. Does nothing
    /// when the text is blank, <see cref="CanSend"/> is <see langword="false"/>, or an image is
    /// still being read.
    /// </summary>
    /// <param name="cancellationToken">Cancels the turn.</param>
    /// <returns>
    /// <see langword="true"/> once the turn has ended, whether it was answered or failed;
    /// <see langword="false"/> if nothing was sent. A view uses it to put focus back in the input
    /// box only when a turn has just finished.
    /// </returns>
    /// <remarks>
    /// Never throws for a failed turn: the failure is shown in the transcript, and the prompt and
    /// its images are put back together. If the user has typed or attached anything since, neither
    /// is, so that no image is ever beside a prompt it was not meant for.
    /// </remarks>
    public async Task<bool> SendAsync(CancellationToken cancellationToken = default)
    {
        if (IsSending || _session is null || ScriptTextProvider is null || _pendingTurnIndex is not null)
        {
            _logger.SendIgnored(
                IsSending ? "a turn is already in flight"
                : _session is null ? "no session is attached"
                : _pendingTurnIndex is not null ? "a proposed edit is still awaiting a decision"
                : "no ScriptTextProvider is configured");
            return false;
        }

        var userMessage = InputText.Trim();
        if (userMessage.Length == 0)
        {
            _logger.SendIgnored("the input box is empty");
            if (_attachments.Count > 0)
            {
                StatusText = "Type a message to go with the image.";
            }

            return false;
        }

        // Otherwise it would miss the message it was meant for, and go with the next one instead.
        if (_imageReads > 0)
        {
            _logger.SendIgnored("an image is still being read");
            StatusText = WaitingForImageStatus;
            return false;
        }

        // Checked when each was attached, but perhaps for another conversation.
        ScriptChatImage[] images = [.. _attachments];
        if (_session.DescribeImageExcess(images) is { } excess)
        {
            _logger.SendIgnored("the conversation cannot hold the attached images");
            StatusText = excess;
            return false;
        }

        IsSending = true;
        _attachments.Clear();
        InputText = string.Empty;
        _recall.Reset();
        RaiseStateChanged();
        StatusText = "Thinking…";

        // The host may attach a different session while the turn is in flight — switching
        // targets, or replacing them outright. The reply belongs to the session it was sent on,
        // which records it either way; the transcript only shows it if that session is still the
        // one attached.
        var session = _session;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Captured before the call so the diff is against what the model actually saw, even
            // if the user edits the buffer while the turn is in flight.
            var script = ScriptTextProvider() ?? string.Empty;

            _logger.SendRequested(userMessage.Length, script.Length);

            _transcript.Add(ChatTranscriptEntry.ForTurn(
                new ChatTurn { Role = ChatTurnRole.User, Text = userMessage, Attachments = images },
                script));

            var result = await session.SendAsync(userMessage, script, images, cancellationToken).ConfigureAwait(true);

            _logger.SendCompleted(
                stopwatch.ElapsedMilliseconds,
                result.ProposedEdit,
                result.SymbolsLookedUp.Count);

            if (!ReferenceEquals(session, _session))
            {
                return true;
            }

            ShowReply(session, script);
            StatusText = IdleStatusText;
        }
        catch (Exception ex)
        {
            // The UI is the end of the line for this exception — rethrowing from an event
            // handler would take the host app down, so it is surfaced and logged instead.
            _logger.SendFailed(stopwatch.ElapsedMilliseconds, ex.GetType().Name, ProviderFailure.StatusCodeOf(ex));

            if (!ReferenceEquals(session, _session))
            {
                return true;
            }

            _transcript.Add(ChatTranscriptEntry.ForFailure($"That turn failed: {ProviderFailure.DescribeTurn(ex, images.Length > 0)}"));
            StatusText = "Last turn failed.";

            // The input was cleared before the call; put it all back so a retry is one keypress,
            // but never mixed with anything the user has started since.
            if (InputText.Length == 0 && _attachments.Count == 0 && _imageReads == 0)
            {
                InputText = userMessage;

                foreach (var image in images)
                {
                    _attachments.Add(image);
                }
            }
        }
        finally
        {
            IsSending = false;
            RaiseStateChanged();
        }

        return true;
    }

    /// <summary>
    /// Hands the pending edit to <see cref="ScriptTextSetter"/> and records it as accepted. If it
    /// cannot be applied it stays pending, with the reason on the status line.
    /// </summary>
    public void AcceptEdit()
    {
        if (!TryGetPendingTurn(out var session, out var index, out var turn))
        {
            _logger.EditActionIgnored();
            return;
        }

        if (ScriptTextSetter is null)
        {
            _logger.EditApplyHadNoSetter();
            StatusText = "No editor is wired up, so the edit could not be applied.";
            return;
        }

        if (turn.ProposedHunks is not null && ScriptTextProvider is null)
        {
            // A patch applies against a fresh read of the buffer, not the frozen baseline used
            // to render the diff — unlike a full-script replacement, it genuinely needs a source.
            _logger.EditApplyHadNoSetter();
            StatusText = "No script source is configured, so the patch could not be applied.";
            return;
        }

        string script;

        try
        {
            // A patch is re-applied to the buffer's current contents rather than the frozen
            // baseline the diff was rendered against, so it fails cleanly here if the buffer has
            // changed since the proposal was made, instead of silently overwriting an edit the
            // user made in the meantime (D19).
            script = turn.ProposedHunks is not null
                ? ScriptPatchApplier.Apply(ScriptTextProvider!(), turn.ProposedHunks)
                : turn.ProposedCode!;

            // Models emit bare "\n", which some editors do not treat as a line break. Normalise
            // here rather than in every host's setter.
            script = script.ReplaceLineEndings();

            ScriptTextSetter(script);
        }
        catch (Exception ex)
        {
            // The patch no longer applied, or the host's setter failed — either way the buffer
            // is in an unknown or unchanged state, so leave the proposal pending rather than
            // marking it accepted.
            _logger.EditApplyFailed(index, ex.GetType().Name, ex.HResult);
            StatusText = $"Could not apply the edit: {ex.Message}";
            return;
        }

        RecordDecision(session, index, turn, EditDisposition.Accepted);

        StatusText = "Edit applied.";
        _logger.EditAccepted(index, script.Length);
        EditAccepted?.Invoke(this, new ScriptEditAcceptedEventArgs(script, turn.EditSummary));
    }

    /// <summary>Records the pending edit as rejected, leaving the script alone.</summary>
    public void RejectEdit()
    {
        if (!TryGetPendingTurn(out var session, out var index, out var turn))
        {
            _logger.EditActionIgnored();
            return;
        }

        RecordDecision(session, index, turn, EditDisposition.Rejected);

        StatusText = "Edit rejected.";
        _logger.EditRejected(index);
    }

    /// <summary>Disposes the chat client <see cref="Configure"/> built, if it built one.</summary>
    public void Dispose()
    {
        _ownedChatClient?.Dispose();
        _ownedChatClient = null;
    }

    /// <summary>What the status line says when a provider is configured and nothing is happening.</summary>
    internal static string DescribeReady(ScriptChatClientOptions options) =>
        $"Ready · {options.Provider} · {options.ModelId}";

    /// <summary>
    /// Reads no further than one byte past the limit, which is enough to know that an image is too
    /// large without holding all of it.
    /// </summary>
    private static async Task<ReadOnlyMemory<byte>> ReadUpToLimitAsync(Stream stream)
    {
        using var data = new MemoryStream();
        var buffer = new byte[81_920];
        int read;

        while (data.Length <= ScriptChatImageLimits.MaxBytesPerImage
            && (read = await stream.ReadAsync(buffer).ConfigureAwait(true)) > 0)
        {
            data.Write(buffer, 0, read);
        }

        return data.ToArray();
    }

    private void RefuseImage(string reason, int byteLength)
    {
        _logger.ImageRefused(byteLength, _attachments.Count);
        StatusText = reason;
    }

    private void ShowReply(ScriptChatSession session, string script)
    {
        var turns = session.Turns;
        if (turns.Count == 0)
        {
            // The host reset the conversation while the turn was in flight.
            return;
        }

        var reply = turns[^1];

        // Switching away and back can replay the conversation after the reply was recorded but
        // before this continuation ran, in which case it is already on screen.
        if (!_transcript.Any(entry => ReferenceEquals(entry.Turn, reply)))
        {
            _transcript.Add(ChatTranscriptEntry.ForTurn(reply, script));
        }

        if (reply.Disposition == EditDisposition.PendingReview)
        {
            _pendingTurnIndex = turns.Count - 1;
        }
    }

    private void RecordDecision(ScriptChatSession session, int index, ChatTurn decided, EditDisposition disposition)
    {
        session.SetEditDisposition(index, disposition);

        for (var i = 0; i < _transcript.Count; i++)
        {
            if (ReferenceEquals(_transcript[i].Turn, decided))
            {
                _transcript[i] = ChatTranscriptEntry.ForTurn(session.Turns[index], session.GetScriptBaseline(index));
                break;
            }
        }

        _pendingTurnIndex = null;
        RaiseStateChanged();
    }

    private bool TryGetPendingTurn(
        [NotNullWhen(true)] out ScriptChatSession? session,
        out int index,
        [NotNullWhen(true)] out ChatTurn? turn)
    {
        session = _session;
        index = _pendingTurnIndex ?? -1;
        turn = null;

        if (session is null || index < 0)
        {
            return false;
        }

        var turns = session.Turns;
        if (index >= turns.Count
            || turns[index] is not { Disposition: EditDisposition.PendingReview, HasProposedEdit: true } candidate)
        {
            return false;
        }

        turn = candidate;
        return true;
    }

    private void RaiseStateChanged()
    {
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(IsSending));
        OnPropertyChanged(nameof(CanSend));
        OnPropertyChanged(nameof(CanDecide));
    }

    private void SetField(ref string field, string value, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
