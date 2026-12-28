# CDS.ScriptChat.Core

Provider-agnostic conversation engine behind the CDS.ScriptChat script+chat
panel, with Roslyn-backed symbol lookup so the assistant answers from your real
API rather than from recall. Built on `Microsoft.Extensions.AI.IChatClient`, so
the provider (Claude or OpenAI) is a configuration choice. It has no UI of its
own and depends on no UI framework.

What it gives you:

- `ScriptChatSession` — the conversation, including the script the assistant is
  reasoning about.
- `ScriptChatImage` — a PNG, JPEG, GIF or WebP image to send with a message:
  `session.SendAsync(message, script, [image], cancellationToken)`. A
  conversation holds up to 20 images and 60 MB, with at most 7.5 MB each.
  Anything over is refused, never shrunk. If you shrink or convert an image
  yourself, give the original size and pixel type in its `Description`, which is
  sent to the model with it.
- `ScriptEditProposal` / `ScriptDiff` — a full-script rewrite, surfaced as a
  diff for the host to accept or reject.
- `ScriptEditHunk` / `ScriptPatchApplier` — a targeted find/replace patch: one
  or more anchored old-text/new-text hunks, for a small, localised change
  instead of rewriting the whole script. A hunk applies only if its anchor
  matches the current script exactly once; otherwise it fails closed with a
  clear reason rather than guessing.
- Either way, proposals arrive as structured tool calls and are never applied
  automatically or parsed out of markdown fences.
- `ScriptChatSessionOptions.ForHostApi(typeof(MyGlobals))` — the batteries-included
  path. Name one type and you get both halves: an orientation index generated
  from it by reflection, and a working `lookup_symbol` resolved against your own
  assemblies. Because both come from the same type, what the assistant is told
  exists and what it can ask about cannot drift apart.
- `HostApiIndex` / `RoslynSymbolResolver` / `MetadataCompilation` — those two
  halves on their own, for a host that wants one and not the other.
- `RoslynSymbolLookupProvider` — also takes a live
  `Func<CancellationToken, Task<Compilation?>>`, if your editor already produces
  a compilation.
- `ISymbolLookupProvider` — still the hook by which a host with its own symbol
  engine answers instead. `lookup_symbol` is offered to the model only when
  something can actually answer it.
- `ScriptChatController`, `ScriptChatHostController` and
  `ScriptChatSettingsController` — everything a chat panel does apart from
  drawing it, for building your own UI. They raise `INotifyPropertyChanged` and
  expose the transcript as an observable collection. Use them from the UI thread,
  and dispose them when finished with.
- `IApiKeyStore` — per-user API key storage, with `DpapiApiKeyStore` for Windows
  and `KeychainApiKeyStore` for macOS. A Keychain call can block while macOS asks
  the user for permission.
- `ScriptChatTarget` — describes one of a host's scripts (name, read/write
  delegates, session-options factory) for a `ScriptChatHostPanel` to drive a
  conversation per script.

> Set `<GenerateDocumentationFile>true</GenerateDocumentationFile>` in your app.
> Roslyn only finds an assembly's documentation when the `.xml` is deployed
> beside the `.dll`; without it every lookup returns a correct signature with no
> prose, which looks fine and isn't.

For a ready-made UI on top of this, see
[CDS.ScriptChat.WinForms](https://www.nuget.org/packages/CDS.ScriptChat.WinForms) or
[CDS.ScriptChat.Avalonia](https://www.nuget.org/packages/CDS.ScriptChat.Avalonia).

**Bring your own key.** A key is stored only if you supply an `IApiKeyStore`, and
is never logged or transmitted anywhere except the provider SDK call itself.

**Images are sent to the provider again with every later message** in the same
conversation, as the whole file, including any location stored in a photo. Claude
requests use Anthropic's prompt caching. Read
[what leaves the user's computer](https://github.com/nooogle/CDS.ScriptChat#what-leaves-the-users-computer)
before you let users attach images.

MIT licensed.

Full docs, screenshots, and the design record: [GitHub repo](https://github.com/nooogle/CDS.ScriptChat).

## Credits

Package icon: [Seo and web icons created by Yogi Aprelliyanto — Flaticon](https://www.flaticon.com/free-icons/seo-and-web)
