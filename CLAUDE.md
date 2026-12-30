# CLAUDE.md

A script and chat panel library for .NET desktop apps: a UI-free Core with WinForms and Avalonia panels on top.

`cds.scriptchat.design.md` holds the architecture, status and decision log. Read its Status section and the decisions
that touch your change (the D numbers below) before writing code. If you disagree with a decision, say so rather than
quietly departing from it. `gh issue list` shows what is next.

## Commands

```bash
dotnet build
dotnet run --project tests/CDS.ScriptChat.Core.Tests
dotnet run --project tests/CDS.ScriptChat.Avalonia.Tests
dotnet run --project tests/CDS.ScriptChat.WinForms.Tests     # Windows only
```

Add `-- --filter "FullyQualifiedName~<text>"` to run matching tests only.

## Privacy

- **Never log, cache, write to disk or transmit content, at any level or behind any option.** Content means prompts,
  scripts, replies, summaries, symbol names and signatures, the orientation text, images and API keys. The only exceptions
  are the provider SDK call itself, the provider's own prompt cache and the user's saved API key. Check every new log
  message, cache or diagnostic against this. (D3, D17, D30, D37, D39)
- Logs carry only structure: lengths, counts, timings and IDs. Don't attach an exception whose message can hold content.
  Messages go in each package's one internal log class, with its own event ID band, never inline. (D16)
- Keep `TraceSuppressingLoggerFactory` and the filter on Avalonia's own log in place: both libraries underneath log content
  at `Trace` or `Verbose`. Avalonia Markdown viewers are created in one place, with the privacy settings in D32. (D17, D33)

## Rules

- Panel behaviour goes in the Core controllers. A UI package only draws and handles keys and focus, and doesn't use Core
  internals. (D28, D31)
- WinForms UI is standard Designer classes, editable in Visual Studio. Avalonia UI is XAML with compiled bindings. Neither
  has code-only layout. (D14, D26)
- Script edits arrive only through the `propose_script_edit` and `propose_script_patch` tool calls. Show them as a diff,
  never apply them automatically, and never parse them out of Markdown. (D5, D19)
- Offer a tool to the model only when this host can answer it. (D20)
- Scope is C# script chat plus images, always attached to a script. Not a general assistant, settings changes, MCP or data
  review. Image generation is on hold. (D21, D27, D40)
- Nothing specific to a host goes in the library: no scripting engine, editor control or OpenCvSharp. Roslyn is the one
  exception. (D15, D22)
- Do one milestone, or one step of it, per session, and nothing from later ones.
- British English in comments, docs and UI text.
