namespace CDS.ScriptChat.Core;

/// <summary>
/// A single turn as the panel renders it, top to bottom. This is a display projection
/// over the raw provider message history, not a replacement for it — the session keeps
/// the provider history separately.
/// </summary>
/// <remarks>
/// Properties rather than constructor parameters, so that a turn can carry more in a later
/// version without breaking code that creates one (D28).
/// </remarks>
public sealed record ChatTurn
{
    /// <summary>Gets who produced the turn.</summary>
    public required ChatTurnRole Role { get; init; }

    /// <summary>Gets the prose for the turn, if any.</summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets the images sent with the turn, oldest first. Empty for the assistant's turns. They are
    /// held in memory for as long as the conversation is.
    /// </summary>
    public IReadOnlyList<ScriptChatImage> Attachments { get; init; } = [];

    /// <summary>
    /// Gets the complete replacement script proposed by this turn, or <see langword="null"/> when
    /// it proposed no edit or proposed <see cref="ProposedHunks"/> instead.
    /// </summary>
    public string? ProposedCode { get; init; }

    /// <summary>
    /// Gets the find-and-replace hunks proposed by this turn via <c>propose_script_patch</c>
    /// (D19), or <see langword="null"/> when it proposed no edit or proposed a full-script
    /// replacement instead. Mutually exclusive with <see cref="ProposedCode"/> — a turn proposes at
    /// most one kind of edit.
    /// </summary>
    public IReadOnlyList<ScriptEditHunk>? ProposedHunks { get; init; }

    /// <summary>Gets a short description of the proposed edit, when one was proposed.</summary>
    public string? EditSummary { get; init; }

    /// <summary>Gets whether a proposed edit is pending, accepted, or rejected.</summary>
    public EditDisposition Disposition { get; init; }

    /// <summary>Gets a value indicating whether this turn carries a proposed code edit.</summary>
    public bool HasProposedEdit => ProposedCode is not null || ProposedHunks is not null;

    /// <summary>Gives the type name only, because the properties hold content (D17).</summary>
    /// <returns>The type name.</returns>
    public override string ToString() => nameof(ChatTurn);
}
