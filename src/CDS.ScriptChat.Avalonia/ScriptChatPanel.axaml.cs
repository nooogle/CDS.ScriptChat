using System.Collections.Specialized;
using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

using CDS.ScriptChat.Core;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// The script+chat panel: one scrolling transcript of user and assistant turns, an input box,
/// and a send button (D6). Proposed edits are shown as a diff with Accept and Reject.
/// </summary>
/// <remarks>
/// <para>
/// The panel never touches an editor control directly. It reads the script through
/// <see cref="ScriptTextProvider"/> and writes an accepted edit through
/// <see cref="ScriptTextSetter"/>, so the host can back those with any editor (D15).
/// </para>
/// <para>
/// Only drawing, keys and focus are handled here. What the panel does is
/// <see cref="ScriptChatController"/>'s job, shared with every other UI (D28).
/// </para>
/// <para>
/// Creating one filters content out of Avalonia's log for the whole app. See
/// <see cref="AvaloniaLogFilter"/>.
/// </para>
/// </remarks>
public partial class ScriptChatPanel : UserControl, IDisposable
{
    /// <summary>How near the end still counts as being there, to allow for fractional pixels.</summary>
    private const double EndTolerance = 2;

    private TextPresenter? _inputPresenter;

    /// <summary>Whether the transcript should stay at its end as it grows.</summary>
    private bool _isFollowing = true;

    // Runs before the first panel exists, so that nothing about one is logged unfiltered (D33).
    static ScriptChatPanel()
    {
        AvaloniaLogFilter.EnsureInstalled();
    }

    /// <summary>Whether a paste is the text box's own, asked for by <see cref="OnInputPasting"/>.</summary>
    private bool _isPastingText;

    /// <summary>Initialises a new instance of the <see cref="ScriptChatPanel"/> class.</summary>
    public ScriptChatPanel()
    {
        FilePicker = () => AttachableFiles.PickAsync(this);
        AvaloniaLogFilter.EnsureInstalled();

        // Subscribed before the bindings, so that the log filter has been checked by the time a
        // change reaches a control.
        Controller.PropertyChanged += OnControllerPropertyChanged;
        Controller.EditAccepted += OnControllerEditAccepted;
        ((INotifyCollectionChanged)Controller.Transcript).CollectionChanged += OnTranscriptChanged;
        ((INotifyCollectionChanged)Controller.Attachments).CollectionChanged += OnAttachmentsChanged;

        InitializeComponent();

        // On the way down, because the text box handles these itself.
        _inputTextBox.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        _inputTextBox.AddHandler(TextInputEvent, OnInputText, RoutingStrategies.Tunnel);

        _root.DataContext = Controller;
    }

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
        get => Controller.ScriptTextProvider;
        set => Controller.ScriptTextProvider = value;
    }

    /// <summary>
    /// Gets or sets the callback that replaces the script in the host's editor. Invoked only
    /// when the user accepts a proposed edit — never automatically (D5).
    /// </summary>
    /// <remarks>
    /// Leaving this unset makes proposals review-only: the diff is still shown, but Accept
    /// reports that no editor is wired up rather than silently doing nothing.
    /// </remarks>
    public Action<string>? ScriptTextSetter
    {
        get => Controller.ScriptTextSetter;
        set => Controller.ScriptTextSetter = value;
    }

    /// <summary>
    /// Gets or sets the callback that returns the image the host is showing, or
    /// <see langword="null"/> from it when there is none at the moment. Setting it adds an
    /// <b>Attach current image</b> button.
    /// </summary>
    /// <remarks>
    /// Called only when the user presses that button. The image is then shown beside the input box
    /// and is not sent until the user sends a message.
    /// </remarks>
    public Func<ScriptChatImage?>? HostImageProvider
    {
        get => Controller.HostImageProvider;
        set => Controller.HostImageProvider = value;
    }

    /// <summary>
    /// Gets or sets the factory the panel logs through. <see langword="null"/> — the default —
    /// disables logging.
    /// </summary>
    /// <remarks>
    /// Also used for the sessions and clients <see cref="Configure(ScriptChatClientOptions)"/>
    /// builds, so setting this one property instruments the whole chain. No prompt, script,
    /// response, or API key content is ever logged, at any level (D3, D16, D17).
    /// </remarks>
    public ILoggerFactory? LoggerFactory
    {
        get => Controller.LoggerFactory;
        set => Controller.LoggerFactory = value;
    }

    /// <summary>Gets a value indicating whether the panel is ready to send a turn.</summary>
    public bool IsReady => Controller.IsReady;

    /// <summary>
    /// Gets or sets what the status line says whenever the panel is idle and ready, or
    /// <see langword="null"/> for a plain <c>Ready.</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="Configure(ScriptChatClientOptions)"/> sets this to
    /// <c>Ready · {provider} · {model}</c>. A host that builds the chat client itself sets it so
    /// its own users see the same thing.
    /// </remarks>
    public string? ReadyStatus
    {
        get => Controller.ReadyStatus;
        set => Controller.ReadyStatus = value;
    }

    /// <summary>Gets what this panel is a view over.</summary>
    internal ScriptChatController Controller { get; } = new();

    /// <summary>Gets the window showing an image, or <see langword="null"/> while there is none.</summary>
    internal AttachedImageWindow? ImageWindow { get; private set; }

    /// <summary>Gets or sets what opens a link, so that tests never start a browser.</summary>
    internal Func<string, Task<int>> LinkLauncher { get; set; } = LinkOpener.OpenAsync;

    /// <summary>Gets or sets what asks the user for files, so that tests never open a dialogue.</summary>
    internal Func<Task<IReadOnlyList<IStorageItem>>> FilePicker { get; set; }

    /// <summary>Gets or sets what looks for files on the clipboard, so that a test can make it fail.</summary>
    internal Func<IClipboard, Task<IStorageItem[]?>> ClipboardFiles { get; set; } = clipboard => clipboard.TryGetFilesAsync();

    /// <summary>
    /// Builds a client and a fresh session with default options, and attaches it.
    /// </summary>
    /// <param name="clientOptions">The provider, key, and model to use.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void Configure(ScriptChatClientOptions clientOptions) => Configure(clientOptions, null);

    /// <summary>
    /// Builds a client and a fresh session from a provider configuration, and attaches it. This is
    /// how a provider or model change takes effect without restarting the host app.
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
    public void Configure(ScriptChatClientOptions clientOptions, ScriptChatSessionOptions? sessionOptions) =>
        Controller.Configure(clientOptions, sessionOptions);

    /// <summary>
    /// Attaches the conversation this panel drives, clearing whatever was shown before.
    /// </summary>
    /// <param name="session">
    /// The session to drive, or <see langword="null"/> to detach — which is how the panel is
    /// left when no API key is configured.
    /// </param>
    /// <remarks>
    /// The caller keeps ownership of the session's chat client. Use
    /// <see cref="Configure(ScriptChatClientOptions)"/> to have the panel build and own one instead.
    /// </remarks>
    public void AttachSession(ScriptChatSession? session) => Controller.AttachSession(session);

    /// <summary>
    /// Shows the panel as unavailable — used when no API key is configured, so the feature
    /// reads as switched off rather than broken.
    /// </summary>
    /// <param name="reason">A short explanation to show the user.</param>
    public void SetUnavailable(string reason) => Controller.SetUnavailable(reason);

    /// <summary>Removes every turn from the transcript.</summary>
    public void ClearTranscript() => Controller.ClearTranscript();

    /// <summary>
    /// Closes the image window if it is open, disposes the chat client
    /// <see cref="Configure(ScriptChatClientOptions)"/> built, if it built one, and disconnects the
    /// panel from its conversation.
    /// </summary>
    /// <remarks>
    /// Call it when the panel is finished with. Leaving the visual tree does not do it, because
    /// that also happens when the panel's tab is switched away from or its pane is docked elsewhere.
    /// </remarks>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Opens a link from a reply. A failure is logged by its type alone, because the exception's
    /// message contains the address (D17).
    /// </summary>
    /// <param name="url">The address the user clicked.</param>
    internal async void OpenLink(string url)
    {
        try
        {
            var exitCode = await LinkLauncher(url).ConfigureAwait(true);

            if (exitCode != 0)
            {
                LoggerFactory?.CreateLogger<ScriptChatPanel>().LinkOpenFailed("ExitCode", exitCode);
            }
        }
        catch (Exception ex)
        {
            LoggerFactory?.CreateLogger<ScriptChatPanel>().LinkOpenFailed(ex.GetType().Name, ex.HResult);
        }
    }

    /// <summary>Opens an image at full size, with all of its description, in a window.</summary>
    /// <param name="image">The image, whether waiting to be sent or already sent.</param>
    internal void OpenImage(ScriptChatImage image)
    {
        // Only possible when the window could not be made modal.
        ImageWindow?.Close();

        var window = new AttachedImageWindow();
        window.Closed += (_, _) => ImageWindow = null;
        window.ShowImage(image);

        ImageWindow = window;
        ChildWindow.Show(window, this);
    }

    /// <summary>Releases what the panel owns.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        ImageWindow?.Close();

        // Detached first: a turn still in flight finishes against the controller, and must not
        // reach a panel the host has finished with.
        Controller.PropertyChanged -= OnControllerPropertyChanged;
        Controller.EditAccepted -= OnControllerEditAccepted;
        ((INotifyCollectionChanged)Controller.Transcript).CollectionChanged -= OnTranscriptChanged;
        ((INotifyCollectionChanged)Controller.Attachments).CollectionChanged -= OnAttachmentsChanged;
        _root.DataContext = null;
        _root.IsEnabled = false;
        Controller.Dispose();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();
        base.OnAttachedToVisualTree(e);
    }

    private async Task SendCurrentInputAsync()
    {
        if (await Controller.SendAsync().ConfigureAwait(true))
        {
            // Whether this was sent with Enter or a click on Send, hand focus straight back so
            // the next message can be typed immediately.
            _inputTextBox.Focus();
        }
    }

    private async void OnSendButtonClick(object? sender, RoutedEventArgs e)
    {
        await SendCurrentInputAsync().ConfigureAwait(true);
    }

    private void OnAcceptButtonClick(object? sender, RoutedEventArgs e) => Controller.AcceptEdit();

    private void OnRejectButtonClick(object? sender, RoutedEventArgs e) => Controller.RejectEdit();

    private void OnInputText(object? sender, TextInputEventArgs e) => AvaloniaLogFilter.EnsureInstalled();

    private async void OnAttachButtonClick(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageItem> files;
        try
        {
            files = await FilePicker().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await ReportAsync(ex).ConfigureAwait(true);
            return;
        }

        await AttachFilesAsync(files).ConfigureAwait(true);
        _inputTextBox.Focus();
    }

    private void OnAttachHostImageButtonClick(object? sender, RoutedEventArgs e)
    {
        Controller.AttachHostImage();
        _inputTextBox.Focus();
    }

    private void OnRemoveButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ScriptChatImage image })
        {
            Controller.RemoveAttachment(image);
            _inputTextBox.Focus();
        }
    }

    private void OnOpenImageButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ScriptChatImage image }) { OpenImage(image); }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        // Anything else is left unhandled, so that the host can still take it.
        e.Handled = CanTake(e.DataTransfer);
        e.DragEffects = e.Handled ? e.DragEffects & DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (!CanTake(e.DataTransfer))
        {
            return;
        }

        e.Handled = true;

        try
        {
            // Everything is taken out now, because the data is gone once this handler has yielded.
            if (e.DataTransfer.TryGetFiles() is { Length: > 0 } files)
            {
                await AttachFilesAsync(files).ConfigureAwait(true);
            }
            else if (e.DataTransfer.TryGetBitmap() is { } bitmap)
            {
                await Controller.AttachImageAsync(() => EncodeAsync(() => Task.FromResult<Bitmap?>(bitmap))).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            await ReportAsync(ex).ConfigureAwait(true);
        }
    }

    private bool CanTake(IDataTransfer data) =>
        Controller.CanSend && (data.Contains(DataFormat.File) || data.Contains(DataFormat.Bitmap));

    /// <summary>
    /// Attaches what is pasted if it is an image, and otherwise lets the text box have it.
    /// </summary>
    /// <remarks>
    /// Files come first, because macOS puts a copied file's name beside it as text. Then text,
    /// because spreadsheets put a picture of the copied cells beside it. The clipboard can only be
    /// read asynchronously, by which time the text box would have pasted, so it is always stopped
    /// and asked to paste again if the text is wanted.
    /// </remarks>
    private async void OnInputPasting(object? sender, RoutedEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();

        if (_isPastingText || (e as PastingFromClipboardEventArgs)?.Clipboard is not { } clipboard)
        {
            return;
        }

        e.Handled = true;

        // The controller does the looking, so that Enter cannot send the message in the meantime.
        var foundImages = false;
        await Controller.FindAndAttachImagesAsync(async () =>
        {
            var sources = await FindImagesAsync(clipboard).ConfigureAwait(true);
            foundImages = sources.Count > 0;
            return sources;
        }).ConfigureAwait(true);

        if (foundImages)
        {
            return;
        }

        _isPastingText = true;
        try
        {
            _inputTextBox.Paste();
        }
        finally
        {
            _isPastingText = false;
        }
    }

    /// <summary>Gives what opens each file on the clipboard, or its bitmap if there is no text.</summary>
    private async Task<IReadOnlyList<Func<Task<Stream>>>> FindImagesAsync(IClipboard clipboard)
    {
        try
        {
            if (await ClipboardFiles(clipboard).ConfigureAwait(true) is { Length: > 0 } files)
            {
                return Openers(files);
            }

            if (string.IsNullOrEmpty(await clipboard.TryGetTextAsync().ConfigureAwait(true))
                && (await clipboard.GetDataFormatsAsync().ConfigureAwait(true)).Contains(DataFormat.Bitmap))
            {
                return [() => EncodeAsync(() => clipboard.TryGetBitmapAsync())];
            }
        }
        catch (Exception)
        {
            // Another app can have the clipboard locked. Nobody has asked for an image yet, so the
            // text box gets its chance as if there were none.
        }

        return [];
    }

    private Task AttachFilesAsync(IReadOnlyList<IStorageItem> files) => Controller.AttachImagesAsync(Openers(files));

    private static IReadOnlyList<Func<Task<Stream>>> Openers(IReadOnlyList<IStorageItem> files) =>
        [.. files.Select(file => (Func<Task<Stream>>)(() => AttachableFiles.OpenAsync(file)))];

    /// <summary>Encodes a bitmap that has no file, such as a screenshot, as a PNG.</summary>
    private static async Task<Stream> EncodeAsync(Func<Task<Bitmap?>> read)
    {
        using var bitmap = await read().ConfigureAwait(true) ?? throw new IOException("It is no longer there.");
        var png = new MemoryStream();
        await Task.Run(() => bitmap.Save(png, new PngBitmapEncoderOptions())).ConfigureAwait(true);
        png.Position = 0;
        return png;
    }

    /// <summary>Has the controller report a failure as it would one of its own.</summary>
    private Task ReportAsync(Exception exception) =>
        Controller.AttachImageAsync(() => Task.FromException<Stream>(exception));

    private async void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();

        // Enter sends; with Shift, Ctrl or Cmd it is left to the text box, which adds a newline.
        if (e.Key != Key.Enter
            || (e.KeyModifiers & (KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            return;
        }

        e.Handled = true;
        await SendCurrentInputAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Steps through this conversation's earlier prompts, and past the newest one back to whatever
    /// the user had typed.
    /// </summary>
    /// <remarks>
    /// Reached only when the text box has left the key alone, which it does when the caret has
    /// nowhere to go in that direction, so the arrow keys still move around inside a longer prompt.
    /// It also does it part way through a wrapped prompt, which is why the line is checked as well.
    /// </remarks>
    private void OnInputKeyNotUsed(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.None
            && e.Key is Key.Up or Key.Down
            && IsCaretOnEdgeLine(first: e.Key == Key.Up))
        {
            e.Handled = Controller.RecallPrompt(
                e.Key == Key.Up ? PromptRecallDirection.Older : PromptRecallDirection.Newer);
        }
    }

    /// <summary>Whether the caret is on the first (or last) line as displayed, counting wrapped lines.</summary>
    private bool IsCaretOnEdgeLine(bool first)
    {
        if (_inputPresenter?.TextLayout is not { } layout)
        {
            return false;
        }

        // Where a line wraps, one index is both the end of a line and the start of the next, and
        // the text box does not say which of them the caret is drawn at. So either will do.
        var caret = _inputTextBox.CaretIndex;
        var edge = first ? 0 : layout.TextLines.Count - 1;
        return layout.GetLineIndexFromCharacterIndex(caret, trailingEdge: false) == edge
            || layout.GetLineIndexFromCharacterIndex(caret, trailingEdge: true) == edge;
    }

    private void OnInputTemplateApplied(object? sender, TemplateAppliedEventArgs e) =>
        _inputPresenter = e.NameScope.Find<TextPresenter>("PART_TextPresenter");

    private void OnControllerEditAccepted(object? sender, ScriptEditAcceptedEventArgs e) =>
        EditAccepted?.Invoke(this, e);

    private void OnControllerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();

        // Already showing it means the change came from the user typing, and moving the caret
        // would fight them.
        if (e.PropertyName != nameof(ScriptChatController.InputText)
            || (_inputTextBox.Text ?? string.Empty) == Controller.InputText)
        {
            return;
        }

        // SetCurrentValue, because assigning Text would remove its binding.
        _inputTextBox.SetCurrentValue(TextBox.TextProperty, Controller.InputText);
        _inputTextBox.CaretIndex = Controller.InputText.Length;
    }

    private void OnTranscriptChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        AvaloniaLogFilter.EnsureInstalled();

        // A new conversation starts at its end, and so does the user's own prompt: having just
        // sent it, they want to see it wherever they had scrolled to.
        if (e.Action == NotifyCollectionChangedAction.Reset
            || (e.Action == NotifyCollectionChangedAction.Add
                && Controller.IsSending
                && ((ChatTranscriptEntry)e.NewItems![0]!).Turn.Role == ChatTurnRole.User))
        {
            _isFollowing = true;
        }
    }

    /// <summary>An image's description is content, and is about to be shown.</summary>
    private void OnAttachmentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => AvaloniaLogFilter.EnsureInstalled();

    private void OnTranscriptScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var isAtEnd = _scroller.Offset.Y + _scroller.Viewport.Height >= _scroller.Extent.Height - EndTolerance;

        // Avalonia reports everything since the last layout pass as one change, so the user may
        // have scrolled up in the same one that a reply arrived in. Shrinking moves the offset up
        // too, but leaves it at the end.
        if (e.OffsetDelta.Y < 0 && !isAtEnd)
        {
            _isFollowing = false;
        }
        else if (e.ExtentDelta.Y == 0 && e.ViewportDelta.Y == 0)
        {
            _isFollowing = isAtEnd;
        }
        else if (_isFollowing)
        {
            _scroller.ScrollToEnd();
        }
    }
}
