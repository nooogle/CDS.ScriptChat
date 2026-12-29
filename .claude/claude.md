# CLAUDE.md

## Project

CDS.ScriptChat — a reusable script+chat panel library for .NET desktop host
apps, with WinForms and Avalonia panels (Fable, the OpenCvSharp Playground,
potentially GroundTruth). Not
OpenCvSharp-specific; provider-agnostic (Claude/OpenAI/Grok via
`Microsoft.Extensions.AI.IChatClient`).

## Read first

`cds.scriptchat.design.md` (repo root) — architecture, decision log (D1–D41),
use cases, and current status. Read it before writing code. Don't
duplicate its content here; if a rule from there matters for every session,
add a one-line pointer below instead of copying it in full.

Then the GitHub issues (`gh issue list`) for what is actually next.

## Hard rules

- In the WinForms package, all UI is standard Designer classes (`.cs`/`.Designer.cs`/`.resx`,
  `InitializeComponent()`), editable in the VS 2026 Designer. No code-only
  layout. In the Avalonia package it is XAML with compiled bindings. (D14, D26)
- Panel behaviour goes in the Core controllers. A UI package only draws, and handles keys
  and focus. It must not use Core internals. (D28, D31)
- BYOK only. Never hardcode, log, or transmit an API key anywhere except the
  provider SDK call itself. No telemetry on prompt/response content. (D3)
- Logging is MEL via `ILoggerFactory`. Every message, at every level, carries
  only structure (lengths, counts, timings, IDs). API keys at no level. Log messages
  are never inline: each package has one internal log class, with its own event ID band
  (`ScriptChatLog` in Core, `ScriptChatAvaloniaLog` in Avalonia). Do not attach an
  exception whose message can hold content, such as a URL from a reply. (D16)
- **No content-bearing log message, cache, telemetry report, or diagnostic
  artifact may exist anywhere in this library or its samples, at any level —
  removed outright, never just gated behind an opt-in flag or a default.**
  Prompts, scripts, responses, summaries, symbol signatures, the orientation
  blurb, and API keys must never be logged, cached, or transmitted anywhere
  except the direct provider SDK call itself. An opt-in default is not a
  guarantee — a bad actor, a misconfigured host, or another library sharing
  the same logging pipeline can reconfigure it without touching this
  library's code. `ScriptChatSession` enforces this at a hard boundary
  (`TraceSuppressingLoggerFactory`) that also blocks `Microsoft.Extensions.AI`'s
  own `Trace`-level content logging, not just this library's own messages.
  Before adding any new logging, caching, or diagnostics — here or in any
  future feature — check it against this rule. (D17) The one cache allowed is the AI
  provider's own prompt cache. Images are content too. (D39)
- In the Avalonia package, Markdown viewers are created in one place with the privacy settings
  in D32, and Avalonia's own log is filtered. (D32, D33)
- Proposed code edits arrive only via the `propose_script_edit` /
  `propose_script_patch` tool calls and are shown as a diff, never auto-applied,
  never parsed out of markdown fences. (D5)
- **Scope: C# script chat plus images, nothing else.** Image analysis is
  built; image generation is allowed, but on hold (D40). The panel is always attached to a script. Not a
  general in-app assistant, not settings mutation, not MCP, not data review — reopen
  those by arguing against D21, not by working around it. (D21, D27)
- Nothing *host*-specific ships in the library: no CDS.CSharpScripting2, no
  Scintilla, no OpenCvSharp, no assumption about the editor control — the script
  buffer is reached through host-supplied delegates. **Roslyn is the one
  exception** (D22): Core ships a working symbol lookup because defining only the
  interface was measured to cost every adopter ~500 lines of identical code.
  `ISymbolLookupProvider` stays public for a host with its own engine. (D15, D22)
- A tool is advertised to the model only when this host can actually answer it.
  A tool that always fails is worse than an absent one. (D20)
- One milestone per session, or one step where the design doc splits a milestone into
  steps. Stay inside its scope as stated in cds.scriptchat.design.md — don't implement
  later work opportunistically.
- British English in comments and docs.

## When in doubt

Flag disagreement rather than silently deviating from a decision already made
in the design doc's Decision Log.