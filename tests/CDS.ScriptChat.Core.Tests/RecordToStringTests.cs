using System.Reflection;
using System.Runtime.CompilerServices;

using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// A record's generated <c>ToString</c> prints every property, so a host that logs one would log
/// its users' content (D17).
/// </summary>
[TestClass]
public sealed class RecordToStringTests
{
    private const string Content = "secret-content";

    /// <summary>Records whose generated <c>ToString</c> is fine, because no property holds content.</summary>
    private static readonly Type[] s_recordsWithoutContent =
    [
        typeof(ScriptChatModelInfo),
        typeof(ScriptChatProviderPreference),

        // Redacts its key by replacing PrintMembers, and has its own tests.
        typeof(ScriptChatClientOptions),
    ];

    private static readonly ScriptEditHunk s_hunk = new(Content, Content);

    private static IEnumerable<object[]> RecordsWithContent =>
    [
        [new ChatTurn
        {
            Role = ChatTurnRole.Assistant,
            Text = Content,
            ProposedCode = Content,
            ProposedHunks = [s_hunk],
            EditSummary = Content,
            Attachments = [TestImages.PngImage()],
        }],
        [new AssistantTurnResult
        {
            Text = Content,
            Proposal = new ScriptEditProposal(Content, Content),
            PatchProposal = new ScriptPatchProposal([s_hunk], Content),
            SymbolsLookedUp = [Content],
        }],
        [new ScriptEditProposal(Content, Content)],
        [new ScriptPatchProposal([s_hunk], Content)],
        [s_hunk],
        [new ScriptDiffLine(ScriptDiffLineKind.Added, Content)],
        [new SymbolLookupResult { Signature = Content, Namespace = Content, XmlDocSummary = Content, Overloads = [Content] }],
        [new ScriptChatSessionOptions { OrientationBlurb = Content }],
    ];

    [TestMethod]
    [DynamicData(nameof(RecordsWithContent))]
    public void ToString_RecordHoldingContent_GivesOnlyTheTypeName(object record)
    {
        var text = record.ToString();

        text.Should().Be(record.GetType().Name);
    }

    [TestMethod]
    public void ToString_EveryOtherPublicRecord_IsKnownToHoldNoContent()
    {
        var printsItsProperties = typeof(ChatTurn).Assembly.GetExportedTypes()
            .Where(IsRecord)
            .Where(type => type.GetMethod(nameof(ToString), Type.EmptyTypes)!
                .IsDefined(typeof(CompilerGeneratedAttribute)));

        printsItsProperties.Should().BeEquivalentTo(
            s_recordsWithoutContent,
            "a new record must either replace ToString or be listed here as holding no content");
    }

    private static bool IsRecord(Type type) =>
        type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;
}
