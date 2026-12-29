# CDS.ScriptChat — Design & Kickoff

## Purpose

A reusable "script + chat" capability: a panel that lets a user hold a conversation
with an AI assistant about a script open in an editor, where the assistant can
answer questions and propose code edits. Not specific to OpenCvSharp or to any one
host app — the same library should work for Fable's processing scripts, a future
GroundTruth scripting surface, or the OpenCvSharp Playground app, differing only in
which host app supplies the API context and symbol lookups.

This document was the kickoff input for the Claude Code session that built Milestone
1; it now doubles as the running design record. Milestone 1 is **complete** — see
Status below — and later milestones are named but not detailed until they're
scoped, in keeping with the one-milestone-at-a-time approach used for GroundTruth
and Fable.

## Status

- **Milestone 6b** (images in both playgrounds) — **both library steps complete**
  (2026-12-28), D40 and D41. 2.1 was released on 2026-12-29, and the WinForms Playground is connected
  and uses 2.1.1. Both panels now open an attached image at full size, D43 and D44. Next: release
  both as 2.2.
- **Milestone 6** (image analysis) — **code complete** (2026-12-28), D39: Core, then the
  Avalonia panel. Tried with a real key on Windows and macOS by Jon (2026-12-28). See "Milestones 3–7" below.
- **Milestone 5, step 6** (docs and getting 2.0 ready) — **code complete** (2026-12-28), D37 and D38.
  2.0 was released on 2026-12-28.
- **Milestone 5, step 5** (Avalonia sample app and test host) — **complete** (2026-12-28),
  D36. Tried with a real key on Windows and macOS by Jon (2026-12-28).
- **Milestone 5, step 4** (macOS Keychain storage) — **complete** (2026-12-28), D35.
  Prompts checked by hand on a real Mac by Jon (2026-12-28): Allow, Deny, cancel, and a
  locked keychain.
- **Milestone 5, step 3** (Avalonia settings and host panels) — **code complete**
  (2026-12-27), D34.
- **Milestone 5, step 2** (Avalonia chat panel) — **code complete** (2026-12-26). Tested on
  Windows; the macOS CI job runs the same tests.
- **Milestone 4** (shared behaviour in Core) — **code complete** (2026-12-26), D31. Not
  published: 2.0 waits for milestone 5 to prove the API.
- **Milestone 3** (rename to `CDS.ScriptChat`) — **complete** (2026-12-25).
- **Scope was narrowed on 2026-08-24 (D21): C# script chat, nothing else.**
  *(Relaxed for images only on 2026-12-24 — D27.)*
  Planning had drifted toward a general in-app assistant — chat with no script,
  settings query and mutation, MCP transports, data review. Each step was
  defensible and the sum was not. Jobs 6 (host-registered tools) and 7 (settings
  chat) were parked, then deleted from the backlog on 2026-09-24; their write-ups
  are in git history (`git log -p -- todo.features.md`). **Read D21 and D22 before reopening any of it.**
- **Job 5 — the adoption path** — **complete** (2026-08-24). 129 Core + 124
  WinForms tests, solution builds clean. Adopting the library went from ~473 lines
  of adapter and wiring in the first consuming app (plus ~636 lines of Roslyn
  tooling it had to build first) to **two calls**:
  `ScriptChatHostPanel.AddScript(name, read, write, api)` and
  `UseStoredKey(applicationName)`. What landed:
  - **D20** — a tool is offered to the model only when this host can answer it.
    `lookup_symbol` was advertised even against `NullSymbolLookupProvider`, so the
    model called it, heard "not found" every time, and concluded the host's API
    was not real.
  - **D22** — Roslyn ships in Core, superseding D15 for symbol lookup:
    `RoslynSymbolResolver`, `RoslynSymbolLookupProvider`, `MetadataCompilation`,
    `HostApiIndex`, and `ScriptChatSessionOptions.ForHostApi`.
    `ISymbolLookupProvider` stays public for a host with its own engine.
  - **D23** — `ScriptChatHostPanel` is the control an adopter drops in;
    `ScriptChatPanel` is the inner one. One `Type` drives both the orientation
    index and `lookup_symbol`, and wiring order no longer matters.
  - `samples/CDS.ScriptChat.SampleApp` is the worked example and the acceptance
    test — an ordinary app, not a diagnostic harness.
  - **Proved against a real adopter** (2026-08-24): the OpenCvSharp Playground
    and its use-cases demo are migrated onto the new API, 213 net lines lighter,
    launched and confirmed with a live client and both conversations created.
    It found one API defect, now fixed — the status line's
    `Ready · {provider} · {model}` was a one-off write that the next
    `AttachSession` replaced with a plain `Ready.`, so the provider vanished on
    every target switch and at the end of every turn, and `ScriptChatHostPanel`
    never showed it at all. `ScriptChatPanel.ReadyStatus` replaces the one-off
    write.
- **Milestone 1** (UC1, UC3, UC4, UC6) — **complete**. All build-order steps 1–6
  done, acceptance criteria met, tests passing. Packages published as `1.0.0`
  (release mechanics: `.github/workflows/release.yml`).
- **Outstanding from Milestone 1** — both items now closed:
  - ~~The pre-release logging checklist... test host still runs at `Trace`~~ —
    closed 2026-08-14, then hardened the same day. See D17 and "Content-bearing
    logging — removed, not gated" under Logging: content-bearing logging isn't
    just off by default any more, the capability has been removed from the
    library entirely, including the equivalent risk inside
    `Microsoft.Extensions.AI`'s own function-invocation logging.
  - ~~`ScriptChatClientFactory` throws `NotSupportedException` for `OpenAI`~~ —
    closed by milestone 2. `Grok` still throws; remains deferred, not a gap.
- **Milestone 2** (UC2, OpenAI wiring) — **complete**, including live verification
  (66 Core + 77 WinForms, solution builds clean, zero warnings). `ScriptChatClientFactory`
  wires `Microsoft.Extensions.AI.OpenAI` for real; `ScriptChatSession` rewrites
  the frozen `propose_script_edit` tool-result on accept/reject so a later
  turn's history matches what actually happened to the script (UC2). *(Replaced by D38: the
  decision now goes in the next user message.)*
  - **8-angle code review run against the diff** (correctness, efficiency, reuse,
    simplification, altitude, CLAUDE.md conventions, removed-behaviour, cross-file
    tracing). Three independent angles converged on the same root issue — the
    original `FindProposalResultContent` re-derived "last call wins" by scanning
    `response.Messages` for the tool name after the fact, instead of using the
    `CallId` already known at the moment `propose_script_edit` was called — and
    `SetEditDisposition` failed silently if that re-derivation ever missed.
    Fixed: `ProposeScriptEdit` now captures its own `CallId` via
    `FunctionInvokingChatClient.CurrentContext` at invocation time; the lookup is
    a single-pass match on a known ID instead of a two-pass scan-and-guess; and a
    missed reconciliation now logs `EditDispositionReconciliationMissed`
    (Warning, event 1033) instead of failing silently.
  - A genuine thread-safety gap was also found and fixed: `SendAsync` awaits the
    provider with `ConfigureAwait(false)`, so `AddTurn` can resume on a
    thread-pool thread while a host's UI thread calls `SetEditDisposition` for an
    *earlier*, still-pending turn — an unguarded `List<T>` race (pre-existing for
    `_turns`, widened by this milestone's new `_turnProposalResults` list). Fixed
    with a single `Lock` guarding the three turn-parallel lists.
  - A minor closure-capture nit (the OpenAI `ConfigureOptions` delegate closed
    over the whole `ScriptChatClientOptions`, including the API key, instead of
    just the one `int` it needed) was also fixed, per D3's spirit.
  - **New test coverage added post-review**: `OpenAIWireFormatTests` (a fake
    `HttpMessageHandler`-backed transport proves `MaxOutputTokens` actually
    reaches the real OpenAI SDK's request body, that an explicit per-call
    ceiling — e.g. the settings panel's cheap "test connection" probe — isn't
    overridden by the configured default, and that a real tool-call response
    parses correctly); `ScriptChatSessionOpenAIIntegrationTests` (the big one —
    a full `ScriptChatSession` wired to a fake-transport-backed real OpenAI
    client, proving the entire `CallId` capture → wire round-trip → disposition
    rewrite chain works end to end, not just against the hand-rolled
    `FakeChatClient` used elsewhere); OpenAI-parameterised guard-clause tests;
    a panel-level "`Configure` with OpenAI succeeds" test.
  - **Verified live against the real OpenAI API** (2026-08-14, Jon, own key —
    BYOK, D3). Everything above was covered by tests against a fake key and a
    fake HTTP transport only up to this point; the automated suite still never
    touches a real key, by design.

## Non-goals (v1)

- Multi-file / multi-script context in a single conversation
- Automatic application of proposed edits without explicit user accept
- Telemetry or analytics on prompt/response content
- Streaming token-by-token display (deferred — see D9 and UC7)
- Any bundled or shared API key — this is BYOK only, always

## Architecture

Three packages and a test host, split so that no AI/SDK dependency ever leans on a UI
framework, no UI package ever leans on a specific AI provider, and nothing in the
library leans on any particular host app's scripting stack (D15):

**1. `CDS.ScriptChat.Core`** (no UI framework, no editor; Roslyn since D22, for
symbol lookup only)
- `ScriptChatSession` — holds conversation state, sends turns, interprets results.
  Built on `Microsoft.Extensions.AI.IChatClient`, provider-agnostic.
- `ScriptChatClientFactory` — the only place that knows Claude/OpenAI/Grok exist.
  Constructs an `IChatClient` per provider; everything else consumes the interface.
- `ISymbolLookupProvider` — abstraction the host app implements to answer
  "what does this symbol look like" (see below). Core ships a working Roslyn one (D22) and
  a no-op; a host with its own engine supplies its own.
- `ScriptChatController`, `ScriptChatHostController`, `ScriptChatSettingsController` — what
  the panels do, shared by every UI package (D28, D31).
- `IApiKeyStore` and `DpapiApiKeyStore` — key storage (D31).
- `AssistantTurnResult`, `ChatTurn` — result/display types (see Data Model).

**2. `CDS.ScriptChat.WinForms`**
- The panel `UserControl`: single scrolling transcript (see UI section), input
  box, send button, diff/accept UI for proposed edits.
- Reads and writes the script through host-supplied delegates, so the library
  takes no dependency on any specific editor control (D15).
- A settings sub-panel: provider/model choice, key entry, test-connection button.
- Built as standard Designer-generated classes throughout (D14) — every
  control here must be manually editable in the WinForms Designer, not
  assembled programmatically in a constructor.

**3. `CDS.ScriptChat.Avalonia`** (plain `net10.0`)
- `ScriptChatHostPanel`, `ScriptChatPanel` and `ScriptChatSettingsPanel` in XAML with
  compiled bindings, each a view over one of Core's controllers. The host panel shows the
  settings in a window (D34).
- Replies are drawn by MarkView with our settings (D32), and Avalonia's own log is
  filtered (D33).

**4. Test host app**
- Minimal editor + panel wiring in the same solution, playing the same role
  for `CDS.ScriptChat` that Fable plays for the CV pipeline libraries: a place to
  develop and verify the panel in isolation before other apps consume it. This is
  also where a concrete `ISymbolLookupProvider` gets written, as a worked example
  of what a consuming app must supply.

### `lookup_symbol` tool

```
lookup_symbol(symbolName: string, containingType: string?) -> {
  signature: string,
  xmlDocSummary: string?,
  namespace: string,
  overloads: string[]
}
```

**The library does not implement this — the host app does** (D15). `CDS.ScriptChat`
defines `ISymbolLookupProvider` and exposes it to the model as the
`lookup_symbol` tool. Since D22 it also ships a working implementation —
`RoslynSymbolLookupProvider` over the host's own assemblies, reachable in one
call via `ScriptChatSessionOptions.ForHostApi(typeof(MyGlobals))`. A host with
its own engine still implements the interface instead: a live editor
`SemanticModel`, a reflection pass, a hand-maintained table, or a remote service.
`NullSymbolLookupProvider` remains the default, and since D20 it means "there is
no lookup here" — the tool is not advertised to the model at all.

Returning `null` is an ordinary outcome meaning "not found", not an error.

**v1 scope** (D11): whatever the host can answer cheaply and synchronously for a
single named symbol. That is deliberately narrower than what VS/VS Code's
integrated chat can do (workspace-wide symbol search, "find references",
related-file awareness); `ISymbolLookupProvider` is shaped so those can be added
as new methods later without changing v1 callers, rather than trying to match
IDE-chat parity on day one.

### Host app context

Each host app supplies a short curated orientation blurb (two or three
sentences: what kind of scripts these are, the top-level shape of the API, e.g.
"scripts use a pull-based two-script model; components are fetched via
`GetWorkspaceComponent<T>`; this app wraps OpenCvSharp4"). This goes in the
system prompt alongside the `lookup_symbol` tool — orientation up front, detail
on demand. Per D12, `CDS.ScriptChat` checks for a conventional text/YAML file
first, falling back to a host-supplied property if no file is present — a host
app can use whichever fits its own project layout better.

## Decision Log

| # | Decision |
|---|----------|
| D1 | `CDS.ScriptChat` is a standalone library/solution, not folded into CDS.CSharpScripting2, keeping AI/SDK packages out of the scripting library entirely. *(Superseded in part by D15: the library takes no dependency on CDS.CSharpScripting2 at all, not even via an adapter.)* |
| D2 | Provider abstraction is `Microsoft.Extensions.AI.IChatClient`, not a bespoke interface. Provider-specific code lives only in `ScriptChatClientFactory`. |
| D3 | BYOK, client-side only, no proxy/backend, no telemetry on prompt or response content. Feature is fully inert with no key configured. |
| D4 | Library knowledge is tool-based and on-demand (`lookup_symbol`, implemented by the host), not front-loaded API docs in the system prompt. Keeps the prompt small and the answers accurate regardless of which library the script uses. |
| D5 | Code changes arrive via a structured tool call (`propose_script_edit`), shown as a diff, and require explicit accept before touching the editor buffer. Never parsed from free-text code fences. |
| D6 | Single-panel UI: one scrolling transcript interleaving user input and AI output in order, not separate input/output panes. |
| D7 | ~~Direct dependency on Scintilla, no `IScriptSurface` abstraction.~~ **Superseded by D15.** The library must not reference Scintilla; the panel reads and writes the script through host-supplied delegates. This is not the `IScriptSurface` abstraction D7 rejected — there is no editor interface to implement, just a getter and a setter the host wires to whatever it uses. |
| D8 | This design doc is a standalone markdown file, independent of any one host app's `CLAUDE.md`, since the library is meant to be consumed by multiple apps. |
| D9 | Streaming is deferred past v1. Tool-call proposals need the full response to parse reliably, and mixing streamed prose with a non-streamed tool result added complexity not worth it for milestone 1. |
| D10 | Switching provider or model mid-session resets the conversation. No cross-provider `ChatMessage` history carryover in v1. |
| D11 | `lookup_symbol` v1 stays scoped to resolving a single named symbol, not full workspace/project-wide search. `ISymbolLookupProvider` is designed as an extension point so a later milestone can grow it toward IDE-chat-level context (references, workspace symbol search, related-file awareness) without breaking v1 callers. |
| D12 | Host-app orientation context supports two sources: a text/YAML file (checked first, if present) or a host-supplied property/delegate as fallback (e.g. `IHostContext.OrientationBlurb`). Either produces the same short string for the system prompt — a host app isn't forced into a file if a property is more natural for it. |
| D13 | Diff granularity is full-script replacement in v1, matching the typical size of scripts in these apps. Line-level diffs are an explicit future milestone, not a v1 concern (see Future Milestones below). *(Superseded by D19: full-script replacement stays as the fallback for large rewrites, but is no longer the only granularity — `propose_script_patch` adds targeted hunks alongside it.)* |
| D14 | Every UI component (panel, settings sub-panel, any dialog) is built as a standard WinForms Designer class — `.cs` / `.Designer.cs` / `.resx` triplet, `InitializeComponent()`, no hand-rolled layout-in-code, no third-party designer-incompatible UI framework. Must open and edit cleanly in the VS 2026 WinForms Designer. Adding transcript items to a container at runtime is data binding, not layout, and is not covered by this rule. *(Limited to the WinForms package by D26; the Avalonia panel is XAML.)* |
| D15 | **Nothing use-case-specific ships in the library.** No Roslyn, no CDS.CSharpScripting2, no Scintilla, no OpenCvSharp — no dependency that presumes a particular host app, scripting engine, or editor control. Symbol lookup is an interface the host implements (`ISymbolLookupProvider`); the script buffer is reached through host-supplied delegates. The library ships a no-op symbol provider so the tool-calling path works out of the box, and the test host app carries the worked example of a real one. Supersedes the `CDS.ScriptChat.Roslyn` project in the original architecture and the Scintilla dependency in D7. *(Superseded in part by D22: Roslyn now ships in Core, because "define the abstraction, never implement it" was measured to cost every adopter 500+ lines of identical code. The rest of D15 — no CDS.CSharpScripting2, no Scintilla, no OpenCvSharp, host-supplied script delegates — still holds.)* |
| D16 | **Logging is standard `Microsoft.Extensions.Logging` throughout, and carries structure only, never content.** Every component takes an `ILoggerFactory` (not a bare `ILogger`), so the whole `Microsoft.Extensions.AI` pipeline — function invocation and the provider round-trips — is instrumented from one property. Every message, at every level, carries only structure — names, lengths, counts, timings, event IDs, exceptions. No message anywhere logs prompt text, response text, proposed scripts, edit summaries, symbol signatures, or the orientation blurb. API keys appear at no level at all (D3) — only a key's length, which is what distinguishes a truncated paste from a wrong key. *(Superseded in part by D17: an earlier version of this decision logged content at `Trace`; that capability has been removed outright, not just gated.)* See "Logging" below. |
| D17 | **No content-bearing log message, cache, telemetry report, or diagnostic artifact may exist anywhere in this library or its samples, at any level — not gated behind an opt-in, removed outright.** Milestone 2's logging review initially fixed the test host defaulting to `Trace` by making `Trace` an explicit opt-in flag; that was rejected as insufficient (2026-08-14) because an opt-in is still a lever something else can pull — a misconfigured host, or another library sharing the same logging pipeline reconfiguring the same provider to `Trace` — with no code change on this library's part. That includes leaks this library doesn't write itself: `Microsoft.Extensions.AI`'s own `FunctionInvokingChatClient` logs full function arguments and results at `Trace` (the entire proposed script, for `propose_script_edit`), and `LoggingChatClient` logs full message and option content at `Trace` — both independent of anything in `ScriptChatLog`. `ScriptChatSession` closes both by wrapping every `ILoggerFactory` it's given in `TraceSuppressingLoggerFactory`, an internal decorator that reports `Trace` as disabled to every logger it hands out, including to those dependencies, regardless of how the underlying provider is configured. This is a hard boundary enforced by the type system at the one chokepoint every logger in this pipeline passes through, not a convention or a default that could be reconfigured back on. *(D39: this covers the library and the user's computer. The AI provider may cache the conversation for a short time.)* |
| D18 | **The transcript is one continuously-appended `MarkdownTextBox`-derived control, not one `ChatTurnView` `UserControl` per turn; Accept/Reject moved from per-turn inline buttons to a single permanent pair below the transcript.** `ChatTurnView` (per-turn `UserControl`, each hosting its own richedit-backed `MarkdownTextBox` and `RichTextBox` for the diff) inside a `FlowLayoutPanel` with `AutoScroll = true` broke mouse-wheel scrolling: a richedit control consumes `WM_MOUSEWHEEL` unconditionally and never bubbles it to its parent, so hovering over any turn's text — not just the diff box — stalled the outer scroll. A single control sidesteps this entirely, since there is nothing above it to chain to; it needed `CDS.Markdown.Lite`'s `MarkdownTextBox` to grow two capabilities it didn't have (`AppendMarkdown` for rendered prose, `AppendPlainText` for unparsed monospaced diff lines with a background colour), added upstream in `CDS.Markdown` 1.5.5 since nothing else consumed the type yet and the interface was ours to change freely. Consequence: a diff can no longer word-wrap independently from prose (one control, one `WordWrap` setting) — accepted, since Markdown code fences already wrapped the same way in the old per-turn control. Moving Accept/Reject off individual turns required a new invariant the panel enforces: **at most one proposal is ever `PendingReview` at a time** — `SendCurrentInputAsync` now refuses to start a new turn while one is outstanding (previously unconstrained; the model could in principle emit a second proposal before the user acted on the first). The decision bar is enabled exactly while that invariant holds a pending turn, disabled otherwise; deciding it appends a short follow-up line to the transcript rather than rewriting the original diff's caption in place. *(WinForms only: the scrolling fault it works around is specific to richedit. The "at most one pending proposal" invariant applies to every panel. See D28.)* |
| D19 | **Job 3 — targeted patch edits use anchored find-and-replace hunks (`{OldText, NewText}`), not a unified-diff format or line-number ranges, via a new `propose_script_patch` tool alongside the unchanged `propose_script_edit`.** Checked what Claude Code's `Edit` tool and GitHub Copilot's `replace_string_in_file`/`multi_replace_string_in_file` tools actually do before designing this: both converge on exact-text anchored search/replace, never line numbers or diff-hunk parsing. Adopting the same technique resolves Job 3's hardest open question for free — "reconciliation when the model's line numbers drift" doesn't apply, because there are no line numbers; the only failure modes are a hunk's `OldText` no longer being present, or being ambiguous (matches more than once), and both fail closed with a clear error rather than attempting a fuzzy re-anchor, matching both tools' precedent. `ScriptPatchApplier.Apply` (`CDS.ScriptChat.Core`) implements this and is used twice: once inside `propose_script_patch` itself, to validate against the script the model was shown and let it retry within the same turn on a bad anchor; again on Accept, against a **fresh** read of the buffer via `ScriptTextProvider` rather than the frozen baseline the diff was rendered against — so a hunk that no longer applies (the user edited the buffer while the proposal sat pending) is caught at apply time instead of silently overwriting that edit. `ChatTurn` gained `ProposedHunks` (nullable, mutually exclusive with `ProposedCode`) rather than replacing `ProposedCode`, so a turn proposes at most one kind of edit and existing full-replacement code paths are untouched. Accept/Reject stays all-or-nothing per proposal via the single permanent bar from D18 — a patch can carry several hunks, but they are accepted or rejected together; per-hunk accept/reject was explicitly scoped out for this milestone. |
| D20 | **A tool is offered to the model only when this host can actually answer it.** `lookup_symbol` was advertised unconditionally, including when `SymbolLookup` was the default `NullSymbolLookupProvider` — which resolves nothing. The model was therefore told an accurate API lookup existed, called it, was told "not found" every single time, and spent turns concluding the host's API wasn't real. That is silent degradation sitting on the default path: worse than having no lookup, because a model with no lookup falls back on recall and says so, while a model with a broken one distrusts the host. Fixed by building the tool list from what the host can back up — `lookup_symbol` is included only when `SymbolLookup` is not `NullSymbolLookupProvider` — and by assembling the system prompt from the same condition, so the prompt never instructs the model to lean on a tool it wasn't given. `NullSymbolLookupProvider` is kept, but its meaning changes from "answers nothing" to "there is no lookup here". Establishes the general rule for any future tool: advertise a capability only where it is real. *(An earlier draft of this decision also introduced a `ScriptChatMode` enum with a `ChatOnly` member, for hosts with no script at all. Withdrawn before commit on 2026-08-24 along with the scope that motivated it — see D21.)* |
| D21 | **Scope narrowed, deliberately: this library is for C# script chat and nothing else.** Milestone-5 planning had drifted toward a general in-app AI assistant — chat with no script, settings query and mutation via host-registered tools, MCP transports, data review. Each step was individually defensible and the sum was not: it produced a package named `ScriptChat` whose headline feature was a mode for having no script, and an architecture whose seams were being drawn for use cases with no customer. Rejected on 2026-08-24 in favour of the original premise. The decisive argument was capacity rather than architecture — this is a single-maintainer library, and a design its maintainer cannot hold in their head is a liability whatever its factoring. Consequences: `ScriptChatMode` withdrawn; Jobs 6 (host-registered tools) and 7 (settings chat) parked with their evidence in `todo.features.md` rather than deleted (deleted 2026-09-24; the evidence survives in git history); the `CDS.ScriptChat` name is correct rather than a compromise; and **D15 is superseded by D22**, because with the audience narrowed to hosts that already have a C# scripting engine, the objections to shipping Roslyn no longer apply to anyone actually being served. *(Relaxed by D27 for image analysis and generation only. Everything else it excluded stays excluded.)* |
| D22 | **Supersedes D15 for Roslyn specifically: `CDS.ScriptChat.Core` ships a working symbol lookup rather than only the interface for one.** D15's rule — define the abstraction, never implement it — produced exactly the outcome it was meant to prevent. Measured on the real adopter (2026-08-24): the OpenCvSharp Playground writes ~473 lines to use this library (`ScriptChatOrientation.cs` 185, `RoslynSymbolLookupProvider.cs` 86, `MainForm.Chat.cs` wiring 202), on top of ~636 lines of Roslyn tooling it had to build first (`ScriptSymbolLookup` 393, `ScriptApiIndex` 208, `ScriptSymbolInfo` 35). The 86-line adapter exists **verbatim twice** in that one repo — once in the app, once in its demo — and its own doc comment names the problem: *"This adapter is the entire cost of choosing your own chat library."* Every adopter writes the same thing, because there is only one sane implementation: obtain a `Compilation`, resolve, and map a four-property record onto `SymbolLookupResult`. So Core gains `RoslynSymbolResolver`, `RoslynSymbolLookupProvider` and `MetadataCompilation`, taking `Microsoft.CodeAnalysis.CSharp`. `ISymbolLookupProvider` stays public and unchanged — a host with its own engine still implements it, and the shipped provider is simply the answer for everyone else. The three objections in the original D15 note are all answered by D21's narrowed scope rather than waved away: **size** (~10 MB against the 11.90 MB of AI SDKs already shipped) is moot when every consumer is a scripting host that already loads Roslyn; **version diamonds** likewise, since those hosts already pin a Roslyn major via CDS.CSharpScripting2; and **irreversibility** cuts the other way now — adding a dependency is non-breaking, and the status quo is costing every adopter 500+ lines today. D15 still holds for everything else: no CDS.CSharpScripting2, no Scintilla, no OpenCvSharp, and the script buffer is still reached through host-supplied delegates. |
| D23 | **`ScriptChatHostPanel` is the control an adopter drops in; `ScriptChatPanel` is the inner one.** Not a new control, a decision about which is the documented entry point. It fell out of building the easy path: the settings button, and therefore `SettingsRequested`, exists only on the host panel, so `UseStoredKey` and `AddScript` can only hang off it — and a single-script host is served perfectly well by a host panel with one target. The adopter-facing surface is now three calls, two of which are usually all that is needed: `AddScript(name, read, write, api)` per script, `UseStoredKey(applicationName)` once, and `LoggerFactory` if the host wants instrumentation. Two supporting decisions: **one `Type` drives both the orientation index and `lookup_symbol`** (via `ScriptChatSessionOptions.ForHostApi`), making structural the invariant the Playground previously maintained by hand — its shared `ComponentTypes` list existed so "what a model is told exists and what it can ask about cannot come apart"; and **wiring order no longer matters** — `SetTargets` previously created no sessions, so calling it after `Configure` left every target dead, and both it and `AddScript` now create sessions whenever a client already exists. `ScriptChatTarget`'s `Func<ScriptChatSessionOptions>` factory is retained but demoted: it exists for a host whose orientation must be captured when a conversation starts (the Playground's counterpart-script snapshot), and is no longer the shape every adopter meets first. |
| D24 | **Two packages, `CDS.ScriptChat.Core` and `CDS.ScriptChat.WinForms`, always released together on one MinVer version.** Reaffirmed 2026-08-24 after explicitly considering a merge. The case for merging: nobody installs Core directly — every consumer references `CDS.ScriptChat.WinForms` and gets Core transitively — so the split is invisible at install time. Rejected because the cost is real (moving ~26 files, a namespace choice that either confuses or breaks every consumer's `using CDS.ScriptChat.Core;`, retargeting `Core.Tests` to `net10.0-windows`, reworking `release.yml`, deprecating a live nuget.org package) and the gain is one fewer package name. The split also earns its keep as a fence: Core cannot reference WinForms, so engine logic cannot drift into the panel. Revisit only if a headless, console or non-WinForms consumer appears. "Room for a future WPF/Avalonia panel" is *not* the reason — rejected as speculative. *(Becomes three packages under D26, still released together on one version. The condition it set for revisiting, a real non-WinForms consumer, has now been met.)* |
| D25 | **The settings panel's model picker shows the provider's live model list, newest first** (2026-11-18). A compiled-in list went stale with every model release. `ScriptChatModelCatalog` asks Claude (`GET /v1/models`) and OpenAI (`GET /v1/models`) through their own SDKs once a key is present, sorted by release date; it and `ScriptChatClientFactory` are now the only provider-aware code (amends D2). `ScriptChatModels` stays as the fallback (no key, fetch failed, Grok) and as the source of the *default*, which is deliberately not "newest" — that would make whatever shipped last, possibly a Haiku, the default. OpenAI's list covers every modality and does not say which models chat, so `IsOpenAIChatModel` filters by name; that filter is the part of this that will need maintenance. Grok is not fetched: it is not wired (D20 in spirit). Lists are held in memory per panel, never on disk; the key goes only to the provider SDK call (D3). |
| D26 | **The Avalonia panel lives in this repo, renamed `CDS.ScriptChat`, as a third package `CDS.ScriptChat.Avalonia`** (2026-12-24). All three packages release together on one MinVer version. Core already targets plain `net10.0` with no UI dependency, and CDS.CSharpScripting2 already ships WinForms and Avalonia editors from one repo. A separate repo was rejected because every Core change would have to be published before the Avalonia side could use it, and the image work changes Core. Package IDs do not change. First real host: the OpenCvSharp Playground, which is being ported from WinForms to Avalonia. *(Corrected 2026-12-25: it will be a new app, `CDS.OpenCvSharp5Playground`; the WinForms Playground stays.)* |
| D27 | **Scope is now C# script chat plus images** (2026-12-24, Jon; relaxes D21). Image analysis and image generation are allowed, whether or not a given question refers to the script. The panel is still always attached to a script: chat with no script, settings query and mutation, MCP and data review remain out for D21's reasons. The motivating case is the Playground: ask for an image, then process it with a script. |
| D28 | **Panel behaviour moves into Core and each UI package is a thin view over it; this ships as a breaking 2.0** (2026-12-24). Send, accept/reject, session switching and settings logic would otherwise be written and fixed twice. Public types such as `IApiKeyStore` move from the WinForms namespace into Core. The only known consumer is the Playground. Message and turn types are made extensible in the same release so that images do not force a 3.0. |
| D29 | **The first Avalonia release supports saved API keys on Windows and macOS** (2026-12-24). Windows keeps DPAPI with the same file location and entropy, so a ported app still finds its users' existing keys. macOS uses Keychain through its native API, never the `security` command-line tool, because a key passed as an argument can be visible to other processes (D3). Linux has no built-in store: the host supplies an `IApiKeyStore`, or the key lasts for the session. |
| D30 | **Images follow the same rules as scripts** (2026-12-24). They are content, so never logged, cached or written to disk by the library (D17); logs may carry only counts, byte lengths and media types. A generated image reaches the host only when the user chooses to use it, through a host-supplied callback (D5 in spirit). Generation has its own provider and key configuration, because the chat provider may not offer it, and is advertised to the model only when configured (D20). Core supports images for every panel; Avalonia gets the UI first, and WinForms when a host asks. |
| D31 | **The shared behaviour is three public controllers in Core: `ScriptChatController`, `ScriptChatHostController` and `ScriptChatSettingsController`** (2026-12-26). They use plain `INotifyPropertyChanged` and an observable transcript, with no MVVM package. Public rather than internal because the packages can be installed at different versions, and a UI package that relied on Core's internals would then fail at run time; `InternalsVisibleTo` is for test projects only. Supporting decisions: **the view keeps whatever depends on the control** — which key press is a recall, whether the caret is on the first or last displayed line, focus, colours. **A decision on an edit replaces its transcript entry**; the WinForms view, which can only append (D18), draws that as a follow-up line. **Controllers resume on the caller's synchronisation context**, the one exception to `ConfigureAwait(false)` in Core. **`DpapiApiKeyStore` is in Core** and takes the `ProtectedData` package, so that both UI packages share it. **`IApiKeyStore` stays synchronous**, accepting that a macOS Keychain prompt may block the UI while it is open. |
| D32 | **The Avalonia transcript shows replies with `MarkView.Avalonia`, configured by us, with one viewer per turn** (2026-12-26). Chosen by trial against 12.5.1; it adds only itself (MIT) and Markdig (BSD-2-Clause) to Avalonia. Drawing Markdig output ourselves was rejected: its core is about 20,000 lines, and selection across blocks is the hard part. **Its defaults are not private**: it fetches remote images. So, on every viewer and never through `MarkdownViewerDefaults`, which belongs to the host: images of every kind are dropped, only `http` and `https` links are kept, a resource resolver that refuses everything is the second barrier, and raw HTML is shown as text (which also keeps `List<int>` in prose intact). A host's `MarkdownViewerDefaults.Extensions` still run on our viewers and can undo all of this, so an extension of ours runs after them, puts the settings back and removes any renderers they added. The exception is a host's `FenceRendererExtension`: MarkView offers no way to remove it, so it still receives code blocks in its language, and adopters must be told. **We open links ourselves**, on a click only, because Avalonia's launcher logs the exception when one fails to open, and that contains the URL. Tables get a minimum column width and scroll sideways (the Avalonia answer to issue #42). A diff is its own control beside the viewer, never a Markdown fence, so a reply cannot imitate one. All turns are built rather than virtualised: 300 turns opened in 1.6 s, and virtualising loses a selection when it scrolls away. Accepted limits: no selection across turns, no C# colouring, and a scroll bar inside a reply cannot be dragged until MarkView fixes its drag-to-select (discussed in its PR 330). It is maintained by one person, so the version is pinned and the privacy tests must pass before any upgrade. |
| D33 | **The Avalonia package filters content out of Avalonia's own log** (2026-12-26, Jon). At `Verbose`, Avalonia logs the value of every property set on any control: replies, prompts, and the text typed into a masked API key box. Off by default, but D17 does not accept a default as a guarantee. Avalonia's logger is one static sink for the whole process, so the filter wraps the host's sink and drops the offending entries for the whole app, not just the panel. That side effect is accepted and must be documented for adopters. **A host that replaces `Logger.Sink` after the filter is installed removes it**, so the panel must cope with that or the limit must be documented. The filter was not built in the trial. *(Built 2026-12-26 in milestone 5, step 2. Measured then: `Warning` leaks too, because a failed binding logs the value it could not convert, and MarkView and Avalonia log whole exceptions. So `Property` entries are dropped, and elsewhere only values known to be safe pass; anything else becomes its type name. Jon accepted that this hides most binding error messages in the host app; the property and path stay, and so do the messages for a null and for a missing member. It is installed by the panel's static constructor and checked again whenever the panel is created, attached, typed into or changed by its controller. `AvaloniaLogFilter.EnsureInstalled` is public for a host that replaces the sink later.)* |
| D34 | **The Avalonia settings open in a modal window, and a key with nowhere to be saved is kept in memory and said to be** (2026-12-27, Jon). A flyout would close on a stray click and lose a typed key, and showing the settings in place would hide the conversation. **The window is new each time and cleared when it closes**, unlike the WinForms dialogue, so that no key stays in a control nobody can see; the cost is fetching the model list again. It is internal, because a closed Avalonia window cannot be shown again; a host wanting its own puts `ScriptChatSettingsPanel` in it. **`UseStoredKey(applicationName)` uses DPAPI on Windows and memory elsewhere** until Keychain storage arrives, and the settings then say it is only kept in memory. Each host panel has its own, so a second one needs the key entered again. The host panel also takes an `IApiKeyStore` with an application name, which WinForms does not. **All three panels are `IDisposable` and leaving the visual tree disposes nothing.** The host panel owns the chat panel, its controller and any open settings window. **A provider's error can quote part of the key**, so in Core, for every UI, a 401, or any provider error that mentions the API key, is shown as "The provider rejected the API key." Failed provider calls and key store failures are logged by type and code, never with the exception; the stack trace is lost, which is accepted. **Forgetting a key does not stop a chat already using it**, and the status line says so; stopping it would discard the conversations. |
| D35 | **On macOS, keys go in the login keychain, one item per application and provider, and saving deletes the old item and adds a new one** (2026-12-28, Jon). The service is `<applicationName>.scriptchat` and the account is the provider's name. **The file-based keychain, not the newer data protection one**, which returned -34018 to an app with no signing entitlement. Items are marked as not synchronising to iCloud. **Never `SecItemUpdate`:** measured on macOS 27.3.1 with two ad-hoc signatures, another build's update reported success, and then neither build could read the key. Delete and add worked, and the new build could read the result. The cost is that if the add fails the old key has gone too; the user is told that the key was not stored and that an earlier one may have been removed, and the new key stays in the box. **What a rebuild does:** changing only managed code leaves the native launcher's signature alone, and the key stays readable. A different ad-hoc signature is refused, so macOS asks the user; saving the key again settles it. **Failures** become the exceptions `IApiKeyStore` names, with the status code as `HResult`: cancelled, denied, locked with nobody to ask, and another program's item are `UnauthorizedAccessException`; an item that is not text is `CryptographicException`; the rest are `IOException`. Settings messages now say what happened instead of naming the exception type. **`ScriptChatSettingsController` is `IDisposable`** and takes no key afterwards, replacing three calls that had to be made in order. **Forgetting a key still does not stop a chat using it** (D34 reaffirmed). |
| D36 | **Core requires no newer a Roslyn than `CDS.CSharpScript2` does, currently 5.12.0** (2026-12-28). #80 moved it to 5.13.0. The script editors depend on `Microsoft.CodeAnalysis.CSharp.Features`, which has no 5.13.0 and accepts only an exactly matching compiler package, so an app using this library with one of those editors could not restore. D22 chose the version to match the hosts, and this restates it as a rule. The Avalonia sample uses both, so a bump that breaks it now fails the build. |
| D37 | **Settled before 2.0, because it is expensive to change afterwards** (2026-12-28, Jon). **`UseStoredKey` handles any exception** from the key store or the host's preference callback, logs its type and code, and leaves the settings usable; it runs as the app starts, and the store can be the host's own. **While an edit waits for a decision the status line says so**, in place of `ReadyStatus`, from the Core controller. **Logs no longer hold symbol names**, which can come from the user's script, nor any exception or the text given to `SetUnavailable`; this narrows D16, which allowed names and exceptions. `TraceSuppressingLoggerFactory` drops every exception, because `Microsoft.Extensions.AI` logs whatever a host's symbol lookup throws. **`ScriptChatModels.ClaudeDefault` is a property**, because a constant is compiled into the host. **The release workflow publishes Core first and stops when a push fails**; before, a failure could pass unnoticed. The remaining positional records stay as they are: a property can be added to one later without breaking callers. |
| D38 | **What has been sent to the model is never changed; a decision on an edit goes in the next user message** (2026-12-28, from the review before 2.0). Until then, accepting or rejecting rewrote the stored tool result, which milestone 2 had chosen over a separate note. Opus 5.6 and Sonnet 5.6 return a 400 when anything before a returned thinking block has changed, and the 5.5 models may, so the message after any accepted or rejected edit could have failed. The conversation now only grows, for every provider. A test over the real Anthropic SDK checks that each request repeats the last one unchanged. **Opus 5.6, the default Claude model, needs an API organisation with 30-day data retention**; one with zero data retention gets a 400 and has to choose another model, such as Sonnet 5.6 or Opus 5.5. The readme says so. |
| D39 | **Images are sent beside the script, kept for the whole conversation, and refused rather than changed when over a limit** (2026-12-28, Jon; milestone 6, #40). **Limits, for a conversation:** 20 images, 60 MB, and 7.5 MB each, in PNG, JPEG, GIF or WebP. Claude sets them: 10 MB for each image as base64, tighter pixel limits above 20 images, and 128 MB for a request. OpenAI allows more. Core recognises the type from the bytes, because both SDKs send any type they are given. Pixel limits are left to the provider. **Earlier images are resent with every message**, because D38 forbids dropping them and Anthropic's context editing is not documented to clear images from user messages. The Files API was rejected: it stores the image with the provider and saves no tokens. **Claude requests now ask for the 5-minute prompt cache.** One 1080p image over ten messages on Opus 5.6 costs about 2 cents instead of 11, or 13 if every gap is longer than the cache lasts; the resent script gets cheaper too, and a conversation of one message costs a quarter more input. **This limits D17's "never cached" to this library and the user's computer**: the provider holds a processed form in memory for a short time. The readmes say so. **A message joins the history only once it is answered**, with or without images. Otherwise one refused image would make every later message fail, and a retry would send the prompt twice. It keeps to D38, because no reply ever followed the message that is left out. Decisions on edits that went with it are told again. **A model that cannot read images** shows as the provider's 400, with a note that images may be the reason. Checking first was rejected, because OpenAI's model list does not say. **After a failure the prompt and its images come back to the input area together, and only if the user has started nothing else**, so that an image never joins a message it was not meant for. For the same reason a message cannot be sent while an image is still being read, or the clipboard is being checked for one. That wait ends after 30 seconds, because a file on a lost network share may never answer. **Resetting a conversation while a turn is in flight keeps nothing of that turn.** `ScriptChatImage` is our own class and not `DataContent`, so that the bytes can be checked and copied, and so that a URL cannot be sent. |
| D40 | **Images for developing an algorithm come before image generation, and an image can carry a description from the host** (2026-12-28, Jon). The main use is a playground app: attach the image being worked on, ask for an algorithm, run it, attach the result and ask again. There will be two such apps, WinForms with OpenCvSharp and Avalonia with OpenCvSharp5, so the WinForms panel gets an image UI now, and milestone 7 waits until that is released. **`ScriptChatImage.Description`** is there because these apps must convert 16-bit images and shrink large ones before sending them, and a model that is not told works out sizes and thresholds from the copy. It is sent as text just before its image. It is content: never logged, and shown to the user beside the image, because the user should see everything that is sent. Turning a `Mat` into a PNG stays in each app (D15). |
| D41 | **The WinForms panel takes images by button, file and paste, but not by drag and drop** (2026-12-28, Jon). Windows gives a drop to the innermost control that accepts drops, and one it refuses goes no further. So a panel that accepted drops would stop a host form's own file drop from working over it, for apps that have never used images. Avalonia passes a refused drop on, so its panel keeps drag and drop. Supporting decisions: **the transcript names a sent image in text**, with its type, size and description, because it is one text control (D18); as plain text and not Markdown, so that the user sees exactly what the model was told. **The description is beside the picture**, because one of a sentence or two would be many short lines below it. **A paste is caught as the text box's paste message**, which covers the keys and the right-click menu. **WebP shows "No preview"**, because Windows Forms cannot decode it and drawing it would need WPF or a package. It is still sent. |
| D42 | **The WinForms panel shows only the start of a long image description, and all of it in a window** (2026-12-29, Jon). A description of a few sentences was a tall, narrow column beside the picture, so it is cut to the picture's height. Clicking it, clicking the picture, or the **…** button opens the whole text in a small read-only window: plain text that scrolls, can be selected, and can be opened from the keyboard. The user must be able to see exactly what the model is told (D40, D41). **Not a tooltip:** it cannot scroll, closes by itself, can be taller than the screen, needs its lines broken by hand, and does not show on a disabled control. **Descriptions can be read at all times**, so while nothing can be sent only the remove buttons are disabled, not the whole area. *(Extended by D43: the window also shows the image. D44 does the same for the Avalonia panel, which until then showed all of the text below the picture.)* |
| D43 | **The WinForms window that shows a description also shows the image, at any zoom, using `CDS.ImageDisplay.WinForms`** (2026-12-29, Jon). The thumbnail is too small to check that the right image is attached, or what a shrunk or converted copy looks like. The picture is what is sent, not the host's original. **An image with no description opens too**, because a pasted one has the same small thumbnail. **The dependency is allowed by D15:** it presumes no host, engine or editor, and on .NET 10 it brings no other package. **The picture is converted to 32 bits per pixel first**, because the control draws 8-bit pictures with its own grey palette, which would be wrong for a palette PNG or GIF. Transparent areas become white, because the control does not always clear what is behind them. *(D44 does the same for the Avalonia panel.)* |
| D44 | **The Avalonia panel opens an attached image in a window too, with `CDS.ImageDisplay.Avalonia`** (2026-12-29, Jon; #100). It does what D42 and D43 settled for WinForms: a long description is cut to three lines below the thumbnail, the window shows the image above all of its description, and images can be opened at all times. It shares only the design, because the two image controls differ. D15 allows the dependency for the reason in D43; it brings only Avalonia. **An image already sent opens from the conversation as well**, which WinForms cannot do because its transcript is one text control (D18). Its description there is still shown whole, and stays selectable, so only the picture opens it. **Pictures are buttons**, so that the keyboard and screen readers can use them. While an image waits to be sent, its picture is not a tab stop, because the **…** button beside it does the same. **The short description runs its lines together**, because Avalonia adds an ellipsis only part way through a paragraph, and text cut at a line break would look complete. **The full-size picture is decoded and copied on a worker thread, one image at a time with the thumbnails**, and let go when the window closes, because it can take 256 MB. Failing for any reason, including too little memory, shows "No preview". **White is drawn behind transparent areas**, or a black line drawing would vanish in the dark theme. The window is modal where the panel is in an Avalonia window, and stands alone where it is not. |

## Logging

Added after milestone 1's first end-to-end run, because a turn that "didn't obviously
work" left nothing behind to diagnose it with. Revised twice since (2026-08-14, see below):
first to stop the test host defaulting to `Trace`, then — on the reasonable objection that a
default is just a lever something else could pull — to remove content-bearing logging from
the library outright rather than gate it.

Each package has one internal log class holding its message templates and event IDs:
`ScriptChatLog` in Core (the WinForms ones moved there with D31, keeping their IDs) and
`ScriptChatAvaloniaLog` in the Avalonia package, which may not use Core's internals. They are
source-generated `[LoggerMessage]` methods, so IDs are stable and a log can be filtered by
ID rather than by matching on prose. ID bands:

| Band | Area |
|---|---|
| 1000–1099 | `ScriptChatSession` — turns, tool calls, proposals, reset |
| 1100–1199 | `ScriptChatClientFactory` — client construction and rejected options |
| 1200–1299 | `HostOrientationResolver` — which of D12's two sources won |
| 2000–2099 | `ScriptChatController` — configure, send, accept/reject |
| 2100–2199 | `ScriptChatSettingsController` — provider changes, apply, connection test, model list fetch |
| 2200–2299 | Key storage — load, save, clear, and any store's failures |
| 2300–2399 | `CDS.ScriptChat.Avalonia` — links that could not be opened |

Six event IDs (1002, 1011, 1013, 1023, 1031, 1203) were content-bearing `Trace` messages and
have been retired, not reused — a log captured before 2026-08-14 may reference them; nothing
after that date will.

The test host supplies a small CSV `ILoggerProvider` (`samples/…/Logging/`), writing one
file per run under `%LOCALAPPDATA%\CDS.ScriptChat.TestHost\logs\`, with a link to it at
the bottom of the window. It lives in the sample, not the library, per D15 — a consuming
app brings its own logging.

### Content-bearing logging — removed, not gated (2026-08-14)

The test host originally ran at `Trace` unconditionally from milestone 1 onward, meaning
**its log file contained the user's script, their messages, the model's replies, and any
proposed edit** on every run. The first fix made `Trace` an explicit `--trace` opt-in
instead of the default. That was the wrong stopping point: a bad actor — or an intermediate
library sharing the same logging pipeline, or a simple host misconfiguration — can
reconfigure a provider's minimum level without touching this library's code at all, so an
opt-in default is not a guarantee, only a convention. It also wouldn't have been enough on
its own: `Microsoft.Extensions.AI`'s own `FunctionInvokingChatClient` and `LoggingChatClient`
log full function arguments/results and full message/option content at `Trace`,
independently of anything `ScriptChatLog` defines — removing this library's own content
messages would have left that dependency-level leak completely open.

What's actually in place now (D37 since added that symbol names and exceptions are not logged
either):

- **Every content-bearing `[LoggerMessage]` this library ever defined has been deleted**, not
  demoted — `SystemPromptContent`, `TurnRequestContent`, `TurnResponseContent`,
  `SymbolLookupContent`, `EditProposalContent`, `OrientationContent`. There is no message left
  anywhere in `ScriptChatLog` that carries a prompt, script,
  response, summary, symbol signature, or the orientation blurb, at any level.
- **`ScriptChatSession` wraps every `ILoggerFactory` it's given in
  `TraceSuppressingLoggerFactory`** before using it for anything — its own logger, and the
  factory handed to `UseFunctionInvocation`. That wrapper reports `Trace` as disabled to every
  logger it creates, unconditionally, regardless of what the underlying provider's minimum
  level is configured to. This is what closes the `Microsoft.Extensions.AI` dependency-level
  leak: `FunctionInvokingChatClient` and any future Trace-level logging a dependency adds
  simply never sees `Trace` reported as enabled, so it never writes.
- **`UseLogging(...)` was removed from the session's pipeline entirely** — it only ever logged
  at `Trace` (per its own documentation, "not logged at other levels"), so under the wrapper
  above it would have been a permanently inert stage.
- **The test host's `--trace` flag was removed again**, since there is nothing left it could
  meaningfully unlock; keeping it would have been misleading rather than protective. The host
  now simply runs at `Information`, unconditionally.
- **Proven, not just asserted**: `ScriptChatSessionLoggingTests` includes
  `SendAsync_EvenWhenTheUnderlyingProviderAllowsTrace_RecordsNoContent` and
  `SendAsync_ProposesAnEditWithTraceAllowed_DoesNotLeakViaFunctionInvocationLogging` — both run
  a turn against a logger provider explicitly configured to accept `Trace` (standing in for a
  reconfigured pipeline) and assert nothing sensitive is recorded, including via
  `Microsoft.Extensions.AI`'s own internals.

Owner: Jon. Closed 2026-08-14. If a future dependency upgrade or a new feature ever seems to
need content at `Trace` again for diagnosis, that is a decision to bring back to this log,
not a default to quietly re-enable — see D17.

## Use Cases

- **UC1** — Single-turn edit request against the script open in the host app's
  editor (e.g. "add denoising then find contours"). **In scope, milestone 1.**
- **UC2** — Multi-turn conversation refining a script across several requests,
  each accepted edit becoming the new baseline. **In scope, milestone 2.** Most
  of the plumbing already exists — `ScriptChatSession` never clears `_history`
  between turns, and `ScriptTextProvider`/`ScriptTextSetter` mean an accepted
  edit is read fresh on the next send. The actual gap: `propose_script_edit`'s
  tool-result message is frozen as "not applied until they accept it" in
  history forever, so after a **rejected** edit the model's own memory of what
  happened can drift out of step with the script it's shown on a later turn.
- **UC3** — Pure Q&A/explanation turn producing no code change (e.g. "why did
  the contour count drop after this change?"). **In scope, milestone 1** — the
  session already distinguishes "text only" from "tool call" responses, so this
  falls out of UC1's plumbing for free.
- **UC4** — On-demand symbol lookup mid-conversation via `lookup_symbol`, answered
  by the host's `ISymbolLookupProvider`. **In scope, milestone 1** — needed for UC1
  to produce reliably correct code.
- **UC5** — Provider/model switch mid-session. **Deferred past milestone 2** —
  resets to a fresh conversation on switch, per D10. Milestone 2 wires up a
  second working provider (OpenAI) but does not scope or test switching to it
  mid-session; that remains for a later milestone.
- **UC6** — BYOK onboarding: enter key, choose provider/model, test connection.
  **In scope, milestone 1.**
- **UC7** — Streaming display. **Explicitly deferred**, see D9.

### Milestone 1 scope

UC1, UC3, UC4, UC6. Single provider wired end-to-end first (Claude, since the
factory and tool-call handling are already proven from earlier prototyping),
then OpenAI/Grok added once the shape is confirmed working. **Complete.**

### Milestone 2 scope

UC2, plus finishing the provider half of D2/Milestone 1: wiring `ScriptChatProvider.OpenAI`
in `ScriptChatClientFactory` so it constructs a real `IChatClient` instead of throwing
`NotSupportedException`. Deliberately **not** in scope:

- **Grok** — stays unwired; nothing has asked for it yet, and doing one provider
  properly (OpenAI, since it has the most obvious host demand) is a cleaner unit of
  work than doing two half-verified ones.
- **UC5 (mid-session provider switch)** — a second working provider makes this
  possible to build, but exercising and testing that workflow is separate work
  left for a later milestone.
- **UC7 (streaming)**, **multi-script host support**, and **local/self-hosted
  provider support** (local providers are now issue #38),
  and the two "Future milestones" items below — all explicitly deferred, not to
  be picked up opportunistically during milestone 2.

#### Build order (milestone 2)

1. **OpenAI wiring** — **done.** `CreateOpenAIClient` added alongside
   `CreateClaudeClient` in `ScriptChatClientFactory`, using
   `Microsoft.Extensions.AI.OpenAI` 10.9.0 (`OpenAIClient(...).GetChatClient(modelId).AsIChatClient()`).
   Since that adapter has no constructor overload to bake in a default token
   ceiling the way Anthropic's does, the ceiling is applied via
   `.AsBuilder().ConfigureOptions(o => o.MaxOutputTokens ??= options.MaxOutputTokens)`
   instead. `ScriptChatProvider.Grok` still throws `NotSupportedException`.
2. **Disposition reconciliation in `ScriptChatSession`** — **done, revised after review;
   replaced by D38, so the mechanism described here is no longer in the code.**
   A `_turnProposalResults` list (parallel to `_turns`) keeps a reference to each
   turn's `propose_script_edit` `FunctionResultContent`. `SetEditDisposition`
   mutates that object's `Result` in place — it's the same instance already
   sitting in `_history` — to "The user accepted/rejected this edit..." once the
   user decides, replacing the frozen "not applied yet" text. The initial version
   found that content by re-scanning `response.Messages` for the tool name
   after the fact; an 8-angle code review converged on this being fragile
   (re-deriving "last call wins" instead of using the `CallId` already known at
   the point of the call, with a silent failure mode if it ever mismatched), so
   `ProposeScriptEdit` now captures its own `CallId` via
   `FunctionInvokingChatClient.CurrentContext` at invocation time and the lookup
   is a single keyed match. A missed reconciliation now logs a Warning
   (`EditDispositionReconciliationMissed`) instead of failing silently. The
   review also found a genuine `List<T>` thread-safety gap (`SendAsync`'s
   `ConfigureAwait(false)` continuation can run `AddTurn` on a thread-pool
   thread concurrently with the host's UI thread calling `SetEditDisposition`
   for an earlier turn) — fixed with a `Lock` around the three turn-parallel lists.
3. **Verification** — **done**, including a real-pipeline check the initial pass
   didn't have: `ScriptChatSessionOpenAIIntegrationTests` builds a full
   `ScriptChatSession` around a real OpenAI SDK client pointed at a fake HTTP
   transport, proving the `CallId` capture → wire round-trip → disposition
   rewrite chain works end to end, not just against the hand-rolled
   `FakeChatClient` used elsewhere. 65 Core + 77 WinForms tests pass, solution
   builds clean with zero warnings. **Live smoke test against the real OpenAI
   API: done** (2026-08-14, Jon, own key).

#### Acceptance criteria (milestone 2)

- A configured OpenAI API key and model can complete a real UC1-style turn
  (text-only answer, and a turn that proposes an edit shown as a diff) —
  matching Claude's behaviour, not a stub. **Met** — covered by wire-format
  tests against a fake transport (`OpenAIWireFormatTests`) and confirmed
  against the real API by Jon on 2026-08-14.
- After a multi-turn conversation where one proposed edit is **rejected** and a
  later one is **accepted**, the model's replies stay consistent with the
  script's actual state — it doesn't act as though a rejected edit took effect.
  **Met** — covered by unit tests against `FakeChatClient`
  (`SetEditDisposition_Accepted/Rejected_TellsTheModelInTheNextUserMessage`, as renamed by D38),
  by a real-OpenAI-wire-format integration test (`ScriptChatSessionOpenAIIntegrationTests`),
  and by Jon's live walkthrough against the real API on 2026-08-14.
- All milestone 1 acceptance criteria still pass (regression bar) — **met**,
  full suite green.

## Milestones 3–7: Avalonia and images

Planned 2026-12-24. Work in this order, never more than one milestone per session.

**Playground dependency reconciled (2026-12-25).** There is no port of the existing
Playground. The first Avalonia host will be a new app in a new repo,
`CDS.OpenCvSharp5Playground`, not yet designed. What is known comes from the design doc
in `CDS.ImageDisplay.Avalonia`, whose image panel that app will use:

- **Timing:** no conflict. The image panel must reach `0.x` packages before the app can
  start, so milestones 4 and 5 are not holding it up. The sample app proves the panel first.
- **Platforms:** it targets macOS, Windows and Linux; milestone 5 is only accepted on
  Windows and macOS. Linux has no built-in key store (D29), so that app must supply an
  `IApiKeyStore` there or ask for the key each session.
- **Images:** no conflict. The panel takes an Avalonia `Bitmap`, which can be decoded from
  the bytes milestone 7 hands over, and can export its image for milestone 6.
- **Existing Playground:** stays on WinForms, so it is the host that has to take the
  breaking 2.0, or remain on 1.x.

### Milestone 3 — rename the repo (D26)

- Rename on GitHub to `CDS.ScriptChat`, and check the NuGet trusted-publishing policy
  names the new repo before the next release.
- Update package URLs, solution name, README, badges, `repos.json` in the parent repo,
  and local clones.
- **Done when** CI passes under the new name and the publishing policy is confirmed.
- **Status: complete (2026-12-25).** Renamed (#77), CI passes, and a new publishing
  policy names `CDS.ScriptChat`. The next release will be the first to use it.

### Milestone 4 — shared behaviour in Core (D28)

- Move send, accept/reject, session switching, settings logic, provider preference and
  the key storage types into Core. WinForms panels become views, still Designer-based.
- Make message and turn types extensible enough to carry attachments later. Do not add
  image features yet.
- **Done when** the WinForms panels behave as before, with the existing tests passing
  apart from namespace and wiring changes. Local pre-release packages only: 2.0 is not
  published until milestone 5 has proved the API.
- **Status: code complete (2026-12-26).** The controllers are described in D31. The macOS CI
  job for Core, planned for milestone 5, came forward to here. Two faults were fixed on the
  way: a reply could be shown twice if its conversation was reattached just as it landed, and
  a script provider that threw left the panel unable to send again.

### Milestone 5 — Avalonia panel (ships as 2.0)

- Match the WinForms panel: host panel, transcript, diff with accept/reject, settings.
  One transcript item per turn, unlike D18.
- **Order, one PR each:** (1) Markdown trial, (2) chat panel, (3) settings and host panel,
  (4) macOS Keychain storage, (5) sample app, (6) docs and the 2.0 release.
- **Step 1 is complete (2026-12-26): D32 and D33.** The trial folder was deleted in step 2,
  which took over its checks as tests; the code is in git history (#81).
- **Step 2 is code complete (2026-12-26):** `ScriptChatPanel` in `CDS.ScriptChat.Avalonia`.
  `ScriptChatController` needed no changes.
- **Step 3 is code complete (2026-12-27):** `ScriptChatHostPanel` and
  `ScriptChatSettingsPanel`, D34. Their controllers' public API needed no changes.
- **Step 4 is complete (2026-12-28):** `KeychainApiKeyStore` in Core, D35. The native
  calls are behind an internal `IKeychain`, so every failure is tested on both platforms; the
  macOS tests also use the real keychain, with prompts turned off for the test process.
- **Step 5 is complete (2026-12-28):** `CDS.ScriptChat.Avalonia.SampleApp`, and
  `CDS.ScriptChat.Avalonia.TestHost` as well, so that both WinForms samples have a
  cross-platform equivalent. They link the WinForms samples' API, canned conversations and CSV
  log. Headless tests take the sample through a question, an accepted edit, a rejected edit and a
  run, with a scripted model.
- **Step 6 is code complete (2026-12-28):** D37, D38, the docs, and a check of the packages. The
  WinForms Playground builds against 2.0 with only the version number changed, and a new
  Avalonia app made from the package readme alone builds and runs.
- **Checked by hand on macOS (Jon, 2026-12-28):** a real Claude conversation with an accepted
  edit, a saved key surviving restarts, and the Keychain prompt from a differently signed build:
  Deny, then saving the key again.
- **Records that hold content print only their type name (2026-12-27, D17).** A record's
  generated `ToString()` prints every property. A test fails if a new public record in Core
  neither replaces it nor is listed as holding no content.
- **Behaviour chosen in step 2:** a decision redraws its turn in place, with no follow-up line.
  Replies are followed only from the end of the transcript, but sending a prompt always scrolls
  to it. The panel is `IDisposable`, because leaving the visual tree may only be a tab change.
- Key storage per D29.
- A sample app using `CDS.CSharpScript2.AvaloniaEditor`; the panel itself takes no
  dependency on it (D15).
- Headless tests under both the Fluent and Fluent2 themes, light and dark. Extend the
  macOS CI job to Avalonia; WinForms stays on the Windows job.
- **Done when** the sample completes a question, an accepted edit and a rejected edit on
  Windows and macOS, and a saved key survives a restart on both. Keychain is checked by
  hand on a real Mac.
- **Done, apart from rejecting an edit by hand on macOS (2026-12-28).** The headless tests cover
  that on both platforms. Publishing 2.0 is a separate step.

### Milestone 6 — image analysis (D30, issue #40)

- Attach by file, paste or drag and drop, plus a hook for the host to offer its own
  current image.
- A model that cannot read images gives a clear error, never a silent drop.
- **Order, one PR each:** (1) Core, (2) the Avalonia panel, its sample and the docs.
- **Step 1 is code complete (2026-12-28):** D39. Tests run the real Anthropic and OpenAI SDKs
  over a fake transport, and check that a later message repeats an earlier image unchanged.
- **Step 2 is code complete (2026-12-28):** the Avalonia panel, its sample and the docs. WinForms
  has no image UI until a host asks for it. *(One has: milestone 6b.)*
- **Behaviour chosen in step 2:** a paste takes files first, because macOS puts a copied file's
  name beside it as text, then text, because spreadsheets put a picture of the copied cells beside
  it, and only then a bitmap, which is attached as PNG. A drop is accepted only while a message
  could be sent, and anything that is not a file or a bitmap is left for the host. Several files
  chosen together are each added or refused, and the status line says how many were refused and
  why. Thumbnails are decoded in memory by a control of our own, which only ever shows a
  `ScriptChatImage`, so D32 still holds for images in replies.
- **The buttons' tooltips say that an image is resent with every later message**, so that the user
  is told where they choose it and not only in a readme.

### Milestone 6b — images in both playgrounds (D40)

- **Order, one PR each:** (1) `ScriptChatImage.Description`, in Core and the Avalonia panel;
  (2) attaching images in the WinForms panel. Then release 2.1, and connect the WinForms Playground.
- **Step 1 is code complete (2026-12-28).**
- **Step 2 is code complete (2026-12-28):** D41. The WinForms panel, its sample and the docs. Tried
  on Windows by Jon (2026-12-28).
- **Fix for 2.1.1 (2026-12-29):** D42. A long description is cut short, with all of it in a window.
- **2.1 was released on 2026-12-29.** The WinForms Playground is connected, and uses 2.1.1.
- **For 2.2 (2026-12-29):** an attached image opens at full size in a window, with its description:
  D43 for WinForms, and D44 for Avalonia (#100).

### Milestone 7 — image generation (D30)

- **On hold until milestone 6b is released (D40).**

- Built on `Microsoft.Extensions.AI.IImageGenerator`, whose OpenAI adapter is in a package
  Core already references. Check whether the API is still marked experimental.
- The transcript shows a preview; **Use image** hands the bytes and media type to the host.
- **Open:** whether to confirm before each paid generation, and whether the user can ask
  for changes to an earlier image.

## Data Model

`ScriptChatSession` sends `IList<ChatMessage>` to the `IChatClient` as before.
Separately, for the panel to render, each turn is captured as:

```csharp
public sealed record ChatTurn
{
    public required ChatTurnRole Role { get; init; }            // User | Assistant
    public string? Text { get; init; }
    public IReadOnlyList<ScriptChatImage> Attachments { get; init; }     // sent with a user turn (D39)
    public string? ProposedCode { get; init; }                  // a full replacement, or
    public IReadOnlyList<ScriptEditHunk>? ProposedHunks { get; init; }   // a patch (D19), or neither
    public string? EditSummary { get; init; }
    public EditDisposition Disposition { get; init; }           // None | PendingReview | Accepted | Rejected
}
```

Properties rather than constructor parameters, so that milestone 6 could add attachments without
a breaking change (D28).

This is the sequence the single panel renders top-to-bottom — it's a display
projection over the raw API message history, not a replacement for it.

## UI shape

One scrolling transcript — a single `MarkdownTextBox`-derived control that
turns are continuously appended into (D18), not one WinForms control per
turn. User turns and assistant turns appear in order, each lightly formatted
(code blocks monospaced, a bold caption distinguishing "answered" turns from
"proposed an edit" turns). A proposed edit renders as a diff inline in its
turn (added/removed lines colour-coded), with Accept/Reject as a single
permanent pair of buttons below the transcript rather than inline per-turn
controls — enabled only while exactly one proposal is awaiting a decision,
disabled otherwise (D18). Images waiting to be sent are small pictures above the input box; once
sent, the transcript names each in a line of text (D41). Accepting hands the new script to the host's setter
delegate and marks that turn's `Disposition`; both accept and reject append a
short follow-up line to the transcript rather than rewriting the original
diff's caption. No separate transcript/preview split — the whole point is one
continuous read-top-to-bottom history, matching how the conversation actually
happened.

## Build order

*(Historical — the order milestone 1 was built in. Roslyn arrived later, in
Job 5 / D22.)*

1. `CDS.ScriptChat.Core` — `ScriptChatSession`, `ScriptChatClientFactory`,
   `AssistantTurnResult`, `ChatTurn`. No Roslyn, no WinForms, no editor.
2. `ISymbolLookupProvider` interface + a no-op implementation, wire
   `lookup_symbol` into `ScriptChatSession` so the tool-calling path is
   exercised without any host wiring.
3. `CDS.ScriptChat.WinForms` — panel skeleton: transcript rendering, input box,
   send button. No diff/accept yet — proposed edits just display as text.
4. Diff/accept UI, wired to replace the script through the host-supplied setter
   on accept.
5. Key storage (DPAPI) + settings sub-panel (provider/model, key entry, test
   connection).
6. Test host app tying it all together, including a concrete
   `ISymbolLookupProvider` as the worked example for consuming apps.
7. Consume from Fable (and later, the OpenCvSharp Playground app), each
   supplying its own `ISymbolLookupProvider`.

## Acceptance criteria (milestone 1)

- Given a script and an instruction implying a code change, the panel shows a
  diff and the buffer is unchanged until Accept is clicked.
- Given a question with no implied code change, the panel shows only text —
  no diff, no phantom edit.
- `lookup_symbol` is observably used (verifiable via a debug log or test) when
  the model's response depends on an API detail not in the orientation blurb,
  and reaches whatever `ISymbolLookupProvider` the host supplied.
- No API key present → panel clearly indicates the feature is unavailable,
  rather than failing silently or throwing.
- Switching provider in settings and sending a new message works without
  restarting the app.

## Open questions

- **File-vs-property convention for D12**: exact file name/path convention
  for the host-app orientation file (e.g. `scriptchat.context.yaml` at the
  host app's root?), and the exact shape of the fallback property interface,
  are left for build-order step 1 to propose rather than fixed here.
- ~~**Milestone 2 — OpenAI adapter package**~~ — resolved: `Microsoft.Extensions.AI.OpenAI`
  10.9.0, matching the `Microsoft.Extensions.AI` version already in use.
- ~~**Milestone 2 — disposition reconciliation mechanism**~~ — resolved: mutate
  the stored `FunctionResultContent.Result` in place (it's settable, and the
  same object instance already sits in `_history`), rather than injecting a
  separate note. *(Reversed by D38: a separate note is what it does now.)*

## Future milestones (deferred by design, not gaps)

- ~~**Line-level diffs**~~ **Done** (D19). Shipped as `propose_script_patch` —
  anchored find-and-replace hunks, not line numbers — alongside the unchanged
  `propose_script_edit`. Per-hunk accept/reject (as opposed to accepting or
  rejecting a whole patch proposal together) remains unscoped; revisit once
  patches have proven themselves in real use.
- **Wider-scope `ISymbolLookupProvider`** (post-D11): workspace-wide symbol
  search, "find references", related-file awareness — moving the interface
  closer to what VS/VS Code's integrated chat can already do, once the v1
  narrow scope shows where it actually falls short in practice. Added as new
  members with default implementations so existing host implementations keep
  compiling. Note D22 raises the stakes: Core now ships `RoslynSymbolResolver`,
  so any widening has to be implemented there as well as defined.
- **An `AddScript` overload taking a live compilation source.** A host whose
  editor already produces a Roslyn `Compilation` currently wires ~5 lines rather
  than the 2 the metadata path needs. Deliberately not added speculatively — the
  Playground migration is the test of whether it is worth it.
- ~~**Multi-script host support**~~ **Done.** Real feedback from extracting the
  OpenCvSharp Playground app. Shipped as `ScriptChatTarget` (Core) and
  `ScriptChatHostPanel` (WinForms, `SetTargets(params ScriptChatTarget[])`),
  generalised to any number of targets rather than the Playground's original
  two. The Playground has migrated onto it.
- **Local/self-hosted provider** (Ollama, LM Studio, llama.cpp): no base-URL
  override exists today; tracked as issue #38. Realistically
  rides on top of the OpenAI wiring landing in milestone 2, once that's proven.

---

## Kickoff prompt (historical — Milestone 1, complete)

> Read this document in full before writing any code. Scope this session to
> **Milestone 1** only (build-order steps 1–3, plus enough of step 4 to display
> a diff — full accept/reject wiring can be a follow-up session). Do not
> implement UC2, UC5, or UC7. All UI must be standard WinForms Designer classes
> (`.cs`/`.Designer.cs`/`.resx`, `InitializeComponent()`) that open cleanly in
> the VS 2026 Designer — no code-only layout, per D14. Ask before making any
> architecture decision not already settled by the Decision Log above; flag
> disagreement rather than silently deviating. British English in comments and
> docs.

## Kickoff prompt (Milestone 2)

> Read this document in full before writing any code, especially the Status
> section and "Milestone 2 scope" under Use Cases. Scope this session to
> **Milestone 2 only**: build-order steps 1–3 there (OpenAI wiring in
> `ScriptChatClientFactory`, disposition reconciliation in `ScriptChatSession`
> for UC2, and end-to-end verification in the test host). Do not implement
> Grok, UC5 (mid-session provider switch), UC7 (streaming), multi-script host
> support, or local/self-hosted provider support — all explicitly deferred, see
> "Milestone 2 scope" and "Future milestones" above. The two open questions
> flagged for milestone 2 (OpenAI adapter package choice; disposition
> reconciliation mechanism) are yours to propose and confirm, not pre-decided.
> All UI must be standard WinForms Designer classes (`.cs`/`.Designer.cs`/`.resx`,
> `InitializeComponent()`) per D14 — this milestone shouldn't need new UI, but if
> it does, the same rule applies. Ask before making any architecture decision not
> already settled by the Decision Log; flag disagreement rather than silently
> deviating. British English in comments and docs.