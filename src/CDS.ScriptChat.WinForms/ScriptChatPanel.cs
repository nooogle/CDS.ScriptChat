using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;

using CDS.ScriptChat.Core;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.WinForms;

/// <summary>
/// The script+chat panel: one scrolling transcript of user and assistant turns, an input box,
/// and a send button (D6). Proposed edits render inline as a diff with Accept and Reject.
/// </summary>
/// <remarks>
/// <para>
/// The panel never touches an editor control directly. It reads the script through
/// <see cref="ScriptTextProvider"/> and writes an accepted edit through
/// <see cref="ScriptTextSetter"/>, so the host can back those with Scintilla, a plain
/// <see cref="TextBox"/>, or anything else (D15).
/// </para>
/// <para>
/// Only drawing, keys and focus are handled here. What the panel does is
/// <see cref="ScriptChatController"/>'s job, shared with every other UI (D28).
/// </para>
/// </remarks>
public partial class ScriptChatPanel : UserControl
{
    private static readonly Color s_addedBackColour = Color.FromArgb(223, 245, 226);
    private static readonly Color s_removedBackColour = Color.FromArgb(255, 226, 226);

    /// <summary>Initialises a new instance of the <see cref="ScriptChatPanel"/> class.</summary>
    public ScriptChatPanel()
    {
        InitializeComponent();
        FilePicker = PickFiles;
        DescriptionViewer = ShowDescription;

        _inputTextBox.TextChanged += (_, _) => Controller.InputText = _inputTextBox.Text;
        Controller.PropertyChanged += OnControllerPropertyChanged;
        Controller.EditAccepted += OnControllerEditAccepted;
        ((INotifyCollectionChanged)Controller.Transcript).CollectionChanged += OnTranscriptChanged;
        ((INotifyCollectionChanged)Controller.Attachments).CollectionChanged += OnAttachmentsChanged;

        _statusLabel.Text = Controller.StatusText;
        UpdateEnabledState();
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
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
    /// Leaving this unset makes proposals review-only: the diff still renders, but Accept
    /// reports that no editor is wired up rather than silently doing nothing.
    /// </remarks>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
    /// <para>
    /// Also used for the sessions and clients <see cref="Configure"/> builds, so setting this
    /// one property instruments the whole chain: the panel, the conversation, function
    /// invocation, and the provider round-trips, each under its own log category.
    /// </para>
    /// <para>
    /// No prompt, script, response, or API key content is ever logged, at any level (D3, D16,
    /// D17) — this isn't a level a host could accidentally enable, the capability doesn't exist.
    /// </para>
    /// </remarks>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ILoggerFactory? LoggerFactory
    {
        get => Controller.LoggerFactory;
        set => Controller.LoggerFactory = value;
    }

    /// <summary>Gets a value indicating whether the panel is ready to send a turn.</summary>
    [Browsable(false)]
    public bool IsReady => Controller.IsReady;

    /// <summary>
    /// Gets or sets what the status line says whenever the panel is idle and ready, or
    /// <see langword="null"/> for a plain <c>Ready.</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="Configure"/> sets this to <c>Ready · {provider} · {model}</c>. A host that
    /// builds the chat client itself sets it so its own users see the same thing.
    /// </remarks>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? ReadyStatus
    {
        get => Controller.ReadyStatus;
        set => Controller.ReadyStatus = value;
    }

    /// <summary>Gets what this panel is a view over, so that <see cref="ScriptChatHostPanel"/> can drive it.</summary>
    internal ScriptChatController Controller { get; } = new();

    /// <summary>Gets or sets what asks the user for files, so that tests never open a dialogue.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Func<IReadOnlyList<string>> FilePicker { get; set; }

    /// <summary>Gets or sets what shows a whole image description, so that tests never open a dialogue.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Action<string> DescriptionViewer { get; set; }

    /// <summary>Gets or sets what reads the clipboard, so that tests never touch the user's.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Func<IDataObject?> ClipboardReader { get; set; } = Clipboard.GetDataObject;

    /// <summary>
    /// Builds a client and a fresh session from a provider configuration, and attaches it.
    /// This is what the settings panel's applied configuration feeds into, and it is how a
    /// provider or model change takes effect without restarting the host app.
    /// </summary>
    /// <param name="clientOptions">The provider, key, and model to use.</param>
    /// <param name="sessionOptions">
    /// Symbol lookup and orientation blurb for the new session. Pass <see langword="null"/> for
    /// defaults.
    /// </param>
    /// <remarks>
    /// <para>
    /// The conversation starts fresh, because history is not carried across providers (D10).
    /// A configuration that cannot produce a client leaves the panel unavailable with the
    /// reason shown, rather than throwing at the caller.
    /// </para>
    /// <para>
    /// The session inherits this panel's <see cref="LoggerFactory"/> unless
    /// <paramref name="sessionOptions"/> names one of its own, so a host that has set the
    /// panel's factory gets the conversation instrumented without wiring it twice.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="clientOptions"/> is <see langword="null"/>.</exception>
    public void Configure(ScriptChatClientOptions clientOptions, ScriptChatSessionOptions? sessionOptions = null) =>
        Controller.Configure(clientOptions, sessionOptions);

    /// <summary>
    /// Attaches the conversation this panel drives, clearing whatever was shown before.
    /// </summary>
    /// <param name="session">
    /// The session to drive, or <see langword="null"/> to detach — which is how the panel is
    /// left when no API key is configured.
    /// </param>
    /// <remarks>
    /// The caller keeps ownership of the session's chat client. Use <see cref="Configure"/> to
    /// have the panel build and own one instead.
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
    /// Handles Up and Down in the input box: steps through this conversation's earlier prompts,
    /// and past the newest one back to whatever the user had typed.
    /// </summary>
    /// <param name="keyData">The key pressed, including any modifiers.</param>
    /// <returns>
    /// <see langword="true"/> if the box's text was replaced; <see langword="false"/> if the key
    /// should keep its normal meaning.
    /// </returns>
    internal bool TryRecallPrompt(Keys keyData)
    {
        if (keyData is not (Keys.Up or Keys.Down))
        {
            return false;
        }

        var older = keyData == Keys.Up;
        return IsCaretOnEdgeLine(first: older)
            && Controller.RecallPrompt(older ? PromptRecallDirection.Older : PromptRecallDirection.Newer);
    }

    internal async Task SendCurrentInputAsync()
    {
        if (await Controller.SendAsync().ConfigureAwait(true))
        {
            // Whether this was sent with Enter or a click on Send, hand focus straight back so
            // the next message can be typed immediately.
            _inputTextBox.Focus();
        }
    }

    /// <summary>
    /// Attaches what is pasted if it is an image, and otherwise leaves it to the text box.
    /// </summary>
    internal async void OnInputPasting(object? sender, CancelEventArgs e)
    {
        // The controller does the looking, so that Enter cannot send the message without an image
        // that is still being read. It asks straight away, before anything is awaited.
        var attaching = Controller.FindAndAttachImagesAsync(() =>
        {
            var sources = ImageSources.FromClipboard(ClipboardReader);
            e.Cancel = sources.Count > 0;
            return Task.FromResult<IEnumerable<Func<Task<Stream>>>>(sources);
        });

        await attaching.ConfigureAwait(true);
    }

    private async void OnSendButtonClick(object? sender, EventArgs e)
    {
        await SendCurrentInputAsync().ConfigureAwait(true);
    }

    private async void OnInputTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (TryRecallPrompt(e.KeyData))
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            return;
        }

        // Enter sends; Shift+Enter or Ctrl+Enter inserts a newline instead.
        if (e.KeyCode != Keys.Enter || e.Shift || e.Control)
        {
            return;
        }

        e.SuppressKeyPress = true;
        e.Handled = true;
        await SendCurrentInputAsync().ConfigureAwait(true);
    }

    private void OnAcceptButtonClick(object? sender, EventArgs e) => Controller.AcceptEdit();

    private void OnRejectButtonClick(object? sender, EventArgs e) => Controller.RejectEdit();

    private async void OnAttachButtonClick(object? sender, EventArgs e)
    {
        IReadOnlyList<Func<Task<Stream>>> sources;
        try
        {
            sources = ImageSources.FromFiles(FilePicker());
        }
        catch (Exception ex)
        {
            // Has the controller report it as it would a failure of its own.
            sources = [() => Task.FromException<Stream>(ex)];
        }

        // Before the wait, because by the end of it the user may be typing in the host's editor.
        _inputTextBox.Focus();
        await Controller.AttachImagesAsync(sources).ConfigureAwait(true);
    }

    private void OnAttachHostImageButtonClick(object? sender, EventArgs e)
    {
        Controller.AttachHostImage();
        _inputTextBox.Focus();
    }

    private void OnRemoveImageRequested(object? sender, EventArgs e)
    {
        if (sender is AttachedImageView { AttachedImage: { } image })
        {
            // First, because removing the control that has focus would send it somewhere else.
            _inputTextBox.Focus();
            Controller.RemoveAttachment(image);
        }
    }

    private void OnImageDescriptionRequested(object? sender, EventArgs e)
    {
        if (sender is AttachedImageView { AttachedImage.Description: { } description })
        {
            DescriptionViewer(description);
        }
    }

    private void ShowDescription(string description)
    {
        using var form = new ImageDescriptionForm();
        form.ShowDescription(description);
        form.ShowDialog(this);
    }

    private IReadOnlyList<string> PickFiles()
    {
        // Emptied, so that it does not suggest the files attached last time.
        _imageFileDialog.FileName = string.Empty;
        return _imageFileDialog.ShowDialog(this) == DialogResult.OK ? _imageFileDialog.FileNames : [];
    }

    private void OnControllerEditAccepted(object? sender, ScriptEditAcceptedEventArgs e) =>
        EditAccepted?.Invoke(this, e);

    private void OnControllerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ScriptChatController.InputText):
                ShowInputText();
                break;

            case nameof(ScriptChatController.StatusText):
                _statusLabel.Text = Controller.StatusText;
                break;

            case nameof(ScriptChatController.CanAttachHostImage):
                _attachHostImageButton.Visible = Controller.CanAttachHostImage;
                break;

            case nameof(ScriptChatController.CanSend):
            case nameof(ScriptChatController.CanDecide):
                UpdateEnabledState();
                break;
        }
    }

    private void OnTranscriptChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                AppendEntry((ChatTranscriptEntry)e.NewItems![0]!);
                break;

            case NotifyCollectionChangedAction.Replace:
                // This transcript can only be appended to (D18), so a decision is a follow-up
                // line rather than a change to the turn already drawn.
                AppendDecision((ChatTranscriptEntry)e.NewItems![0]!);
                break;

            case NotifyCollectionChangedAction.Reset:
                _transcriptTextBox.SetMarkdown(null);
                break;
        }
    }

    private void OnAttachmentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _attachmentsPanel.SuspendLayout();

        // Also covers a reset, which does not say what was there. An image attached twice has two
        // views, so they are matched one for one.
        List<ScriptChatImage> wanted = [.. Controller.Attachments];
        foreach (var view in _attachmentsPanel.Controls.OfType<AttachedImageView>().ToList())
        {
            if (!wanted.Remove(view.AttachedImage!))
            {
                _attachmentsPanel.Controls.Remove(view);
                view.Dispose();
            }
        }

        foreach (var image in wanted)
        {
            var view = new AttachedImageView { CanRemove = Controller.CanSend };
            view.RemoveRequested += OnRemoveImageRequested;
            view.DescriptionRequested += OnImageDescriptionRequested;
            _attachmentsPanel.Controls.Add(view);
            view.ShowImage(image);
        }

        _attachmentsPanel.Visible = Controller.Attachments.Count > 0;
        _attachmentsPanel.ResumeLayout(performLayout: true);
    }

    /// <summary>
    /// Whether the caret is on the first (or last) line as displayed, counting wrapped lines, so
    /// the arrow keys still move around inside a longer prompt.
    /// </summary>
    private bool IsCaretOnEdgeLine(bool first)
    {
        var caret = first
            ? _inputTextBox.SelectionStart
            : _inputTextBox.SelectionStart + _inputTextBox.SelectionLength;
        var edge = first ? 0 : _inputTextBox.TextLength;

        return _inputTextBox.GetLineFromCharIndex(caret) == _inputTextBox.GetLineFromCharIndex(edge);
    }

    private void ShowInputText()
    {
        // Already showing it means the change came from the user typing, and moving the caret
        // would fight them.
        if (_inputTextBox.Text == Controller.InputText)
        {
            return;
        }

        _inputTextBox.Text = Controller.InputText;
        _inputTextBox.SelectionStart = _inputTextBox.TextLength;
        _inputTextBox.ScrollToCaret();
    }

    /// <summary>Appends one turn — role caption, prose, and a proposal's diff if it has one.</summary>
    private void AppendEntry(ChatTranscriptEntry entry)
    {
        if (entry.Turn.Attachments.Count > 0)
        {
            _transcriptTextBox.AppendMarkdown($"**{entry.Caption}**");
            _transcriptTextBox.AppendPlainText(string.Empty);

            // Not as Markdown, which could hide part of what the model was told.
            foreach (var image in entry.Turn.Attachments)
            {
                _transcriptTextBox.AppendPlainText(DescribeSentImage(image));
            }

            _transcriptTextBox.AppendMarkdown(entry.Turn.Text);
        }
        else
        {
            _transcriptTextBox.AppendMarkdown(string.IsNullOrWhiteSpace(entry.Turn.Text)
                ? $"**{entry.Caption}**"
                : $"**{entry.Caption}**\n\n{entry.Turn.Text}");
        }

        if (entry.ProposalChangesNothing)
        {
            _transcriptTextBox.AppendPlainText(string.Empty);
            _transcriptTextBox.AppendMarkdown("*(The proposal is identical to the current script.)*");
            return;
        }

        foreach (var block in entry.DiffBlocks)
        {
            // AppendPlainText never starts its own new paragraph the way AppendMarkdown does, so
            // without this the first line would run straight on from whatever is above it.
            _transcriptTextBox.AppendPlainText(string.Empty);

            foreach (var line in block)
            {
                AppendDiffLine(line);
            }
        }
    }

    /// <summary>Says what an image was, because this transcript holds only text (D18).</summary>
    private static string DescribeSentImage(ScriptChatImage image)
    {
        var kind = image.MediaType["image/".Length..].ToUpperInvariant();
        var size = image.Data.Length < 1_000_000
            ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, image.Data.Length / 1000)} KB")
            : string.Create(CultureInfo.InvariantCulture, $"{image.Data.Length / 1_000_000.0:0.0} MB");

        return image.Description is null ? $"[Image: {kind}, {size}]" : $"[Image: {kind}, {size}] {image.Description}";
    }

    private void AppendDiffLine(ScriptDiffLine line)
    {
        var (marker, backColour) = line.Kind switch
        {
            ScriptDiffLineKind.Added => ("+ ", (Color?)s_addedBackColour),
            ScriptDiffLineKind.Removed => ("- ", (Color?)s_removedBackColour),
            _ => ("  ", null),
        };

        _transcriptTextBox.AppendPlainText(marker + line.Text, backColour);
    }

    private void AppendDecision(ChatTranscriptEntry entry) =>
        _transcriptTextBox.AppendMarkdown(entry.Turn.Disposition == EditDisposition.Accepted
            ? "*Edit accepted.*"
            : "*Edit rejected.*");

    private void UpdateEnabledState()
    {
        _sendButton.Enabled = Controller.CanSend;
        _inputTextBox.Enabled = Controller.CanSend;
        _attachButton.Enabled = Controller.CanSend;
        _attachHostImageButton.Enabled = Controller.CanSend;
        _acceptButton.Enabled = Controller.CanDecide;
        _rejectButton.Enabled = Controller.CanDecide;

        // Not the whole area, because the descriptions must be readable at all times (D42).
        foreach (var view in _attachmentsPanel.Controls.OfType<AttachedImageView>())
        {
            view.CanRemove = Controller.CanSend;
        }
    }
}
