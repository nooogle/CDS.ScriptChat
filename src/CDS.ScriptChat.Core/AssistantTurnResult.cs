namespace CDS.ScriptChat.Core;

/// <summary>
/// The outcome of one assistant turn: prose, an optional proposed edit, and which symbols
/// the model looked up while answering.
/// </summary>
public sealed record AssistantTurnResult
{
    /// <summary>
    /// Gets the assistant's prose response, or <see langword="null"/> when the turn produced no text.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets the proposed full-script replacement, or <see langword="null"/> for a
    /// question-and-answer turn that implied no code change (UC3) or a turn that proposed a patch
    /// instead.
    /// </summary>
    public ScriptEditProposal? Proposal { get; init; }

    /// <summary>
    /// Gets the proposed find-and-replace patch (D19), or <see langword="null"/> when this turn
    /// proposed no edit or proposed a full-script replacement instead. Mutually exclusive with
    /// <see cref="Proposal"/>.
    /// </summary>
    public ScriptPatchProposal? PatchProposal { get; init; }

    /// <summary>
    /// Gets the symbol names the model resolved via <c>lookup_symbol</c> during this turn, in call
    /// order. Exposed so that tool use is observable without trawling a debug log (UC4).
    /// </summary>
    public IReadOnlyList<string> SymbolsLookedUp { get; init; } = [];

    /// <summary>Gets a value indicating whether this turn proposed a code edit.</summary>
    public bool ProposedEdit => Proposal is not null || PatchProposal is not null;

    /// <summary>Gives the type name only, because the properties hold content (D17).</summary>
    /// <returns>The type name.</returns>
    public override string ToString() => nameof(AssistantTurnResult);
}
