# CDS.ScriptChat.WinForms

A drop-in WinForms script+chat panel: the user talks to an LLM about the C#
script they are editing, and the assistant can propose edits to it.

Two calls to adopt it:

```csharp
_chatPanel.AddScript(
    name:  "Inspection",
    read:  () => _scriptTextBox.Text,
    write: script => _scriptTextBox.Text = script,
    api:   typeof(ScriptGlobals));   // drives the orientation index AND lookup_symbol

_chatPanel.UseStoredKey("MyApp");    // key store, settings dialogue, and restore
```

- `ScriptChatHostPanel` — the control to drop in. `AddScript` once per script,
  `UseStoredKey` once. It reaches the host's script buffer through
  caller-supplied delegates, so it works with any editor control (Scintilla, a
  plain `TextBox`, anything) and depends on none of them.
- `ScriptChatPanel` — the inner chat UI, for a host that wants to drive
  sessions itself.
- `ScriptChatSettingsPanel` / `ScriptChatSettingsForm` — provider, model and API
  key configuration, as a panel or a ready-made dialogue. `UseStoredKey` wires
  these up for you.
- Per-user API key storage via Windows DPAPI (`DpapiApiKeyStore`, in Core). Swap
  in your own via `IApiKeyStore`.
- The user can attach images to a message and ask about them. See
  [Images](#images), and read what it says about privacy before you ship.

> Set `<GenerateDocumentationFile>true</GenerateDocumentationFile>` in your app,
> or `lookup_symbol` returns correct signatures with no documentation.

Proposed edits — a full rewrite or a targeted find/replace patch — are shown
as a diff and applied only when the user accepts. Only one proposal is ever
awaiting a decision at a time.

## Images

The user can attach PNG, JPEG, GIF and WebP images with **Attach image…**, or by
pasting an image or image files. Each is shown above the input box, where it can
be removed until the message is sent. The conversation then shows it as a line of
text. A conversation holds up to 20 images and 60 MB, with at most 7.5 MB each.
Anything over is refused with the reason, never shrunk or left out quietly. A WebP
image, or one of more than 64 megapixels, is sent but shown as "No preview".

To offer the image your app is showing, set one callback. It adds an **Attach
current image** button:

```csharp
_chatPanel.HostImageProvider = () =>
    camera.LastFrameAsPng() is { } png
        ? new ScriptChatImage(png, "image/png") { Description = "Camera 1, 4096 x 3072, 16-bit grey, shown here at quarter size and 8-bit" }
        : null;
```

`Description` is optional, and is sent to the model with the image. **Use it if you
shrink or convert the image**, or the model will work out kernel sizes, areas and
thresholds from the copy. The user sees it beside the image and in the conversation.
A long one is cut short beside the image.

Clicking an attached image, or its **…** button, opens it in a window with all of its
description. The mouse wheel zooms and dragging pans.

It is called on the UI thread, and only when the user presses the button.

**Tell your users that an image is sent to the AI provider again with every later
message**, until they start a new conversation or change provider or model. The
whole file goes, including any place and time stored in a photo. See
[What leaves the user's computer](https://github.com/nooogle/CDS.ScriptChat#what-leaves-the-users-computer).

There is no switch to hide **Attach image…**. If your users must not send images,
do not use this version of the panel.

Dropping an image on the panel does nothing, so that a form which accepts dropped
files is not affected.

## Keys and privacy

**Bring your own key.** The key is stored per-user under DPAPI and is never
logged or transmitted anywhere except the provider SDK call itself. Every message
sends the whole conversation to the provider again, and Claude requests use
Anthropic's prompt caching. See
[what leaves the user's computer](https://github.com/nooogle/CDS.ScriptChat#what-leaves-the-users-computer).

Builds on **CDS.ScriptChat.Core**, which holds the provider-agnostic
conversation engine and the behaviour behind these panels.

MIT licensed.

Full docs, screenshots, and the design record: [GitHub repo](https://github.com/nooogle/CDS.ScriptChat).

## Credits

Package icon: [Seo and web icons created by Yogi Aprelliyanto — Flaticon](https://www.flaticon.com/free-icons/seo-and-web)
