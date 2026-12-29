# CDS.ScriptChat.Avalonia

A drop-in Avalonia script+chat panel: the user talks to an LLM about the C#
script they are editing, and the assistant can propose edits to it. Runs on
Windows and macOS, with the Fluent and Fluent2 themes, light and dark. Needs
.NET 10 and Avalonia 12.2.2 or later.

```
dotnet add package CDS.ScriptChat.Avalonia
```

```xml
<Window xmlns:chat="using:CDS.ScriptChat.Avalonia" ...>
  <Grid ColumnDefinitions="*,400">
    <TextBox x:Name="Editor" AcceptsReturn="True" />    <!-- or any script editor -->
    <chat:ScriptChatHostPanel x:Name="ChatPanel" Grid.Column="1" />
  </Grid>
</Window>
```

In the window's constructor, where `ScriptGlobals` is the type your scripts are
written against:

```csharp
ChatPanel.AddScript(
    name: "Processing",
    read: () => Editor.Text ?? "",
    write: script => Editor.Text = script,
    api: typeof(ScriptGlobals));

ChatPanel.UseStoredKey("MyApp");    // settings window, and the key where it can be kept
```

- Call `AddScript` once per script. The user picks one above the chat, and each
  has its own conversation.
- It reaches the script through those two delegates, so it works with any editor
  control and depends on none.
- There is nothing to add to `App.axaml`: the panel carries its own styles.
- Proposed edits are shown as a diff and applied only when the user accepts.
- The user can attach images to a message and ask about them. See
  [Images](#images), and read what it says about privacy before you ship.
- Enter sends; Shift+Enter or Ctrl+Enter adds a line. Up and Down recall earlier
  prompts.
- Call `Dispose` when you have finished with the panel. Removing it from the
  window does not do that, because switching tabs removes it too.

> Set `<GenerateDocumentationFile>true</GenerateDocumentationFile>` in your app,
> or `lookup_symbol` returns correct signatures with no documentation. Add
> `<NoWarn>$(NoWarn);CS1591</NoWarn>` if you do not want a warning for every
> undocumented member.

There is a complete example in
[`samples/CDS.ScriptChat.Avalonia.SampleApp`](https://github.com/nooogle/CDS.ScriptChat/tree/master/samples/CDS.ScriptChat.Avalonia.SampleApp).

## Images

The user can attach PNG, JPEG, GIF and WebP images with **Attach image…**, by
pasting, or by dropping them on the panel. Each is shown above the input box,
where it can be removed until the message is sent. A conversation holds up to 20
images and 60 MB, with at most 7.5 MB each. Anything over is refused with the
reason, never shrunk or left out quietly. One of more than 64 megapixels
is sent but shown as "No preview", to save memory.

To offer the image your app is showing, set one callback. It adds an **Attach
current image** button:

```csharp
ChatPanel.HostImageProvider = () =>
    camera.LastFrameAsPng() is { } png
        ? new ScriptChatImage(png, "image/png") { Description = "Camera 1, 4096 x 3072, 16-bit grey, shown here at quarter size and 8-bit" }
        : null;
```

`Description` is optional, and is sent to the model with the image. **Use it if you
shrink or convert the image**, or the model will work out kernel sizes, areas and
thresholds from the copy. The user sees it below the image. A long one is cut short
until the message is sent.

Clicking an attached image, or its **…** button, opens it in a window with all of its
description. The mouse wheel zooms and dragging pans. Images in the conversation open
too, with a click or from the keyboard.

It is called on the UI thread, and only when the user presses the button.

**Tell your users that an image is sent to the AI provider again with every later
message**, until they start a new conversation or change provider or model. The
whole file goes, including any place and time stored in a photo. See
[What leaves the user's computer](https://github.com/nooogle/CDS.ScriptChat#what-leaves-the-users-computer).

There is no switch to hide **Attach image…**. If your users must not send images,
do not use this version of the panel.

## Where the API key is kept

| | `UseStoredKey("MyApp")` |
|---|---|
| Windows | Encrypted for the current user (DPAPI), in the same place as the WinForms package |
| macOS | In the user's login keychain, on that Mac only |
| Linux | In memory, by that panel alone, until it is disposed or the app closes. The settings window tells the user it is not saved |

**On macOS, sign your app with a stable identity before you ship it.** macOS
trusts a saved key to the app that saved it, going by its code signature. Without
a stable one, an updated app can be asked for permission to use the key, and
`UseStoredKey` blocks until the user answers. If they refuse, the chat stays off
until they enter the key again in the settings. Opening the settings can ask once
more, but the prompts stop once the new key is applied. An app started as
`dotnet MyApp.dll` shares its signature, and so its keys, with everything else
started that way.

The provider and model are remembered on every platform. To keep the key for
longer on Linux, or somewhere else on any platform, supply your own store:

```csharp
ChatPanel.UseStoredKey(new MyKeyStore(), "MyApp");    // your IApiKeyStore
```

## Other ways to use it

- **Your own settings window:** do not call `UseStoredKey`. Handle
  `SettingsRequested`, put a `ScriptChatSettingsPanel` wherever you like, and pass
  what it raises in `ConfigurationApplied` to `Configure`. Call its `Dispose` when
  it closes, which clears the key from it.
- **One script and no buttons:** use `ScriptChatPanel`, the chat on its own, and
  give it the script and the key yourself.

## Privacy

**Bring your own key.** The key goes nowhere except the key store and the
provider SDK call. The key box cannot be copied from, and the settings window is
cleared when it closes.
Prompts, scripts, images and replies go only to that provider. This package never
logs them or writes them to disk. The provider may cache them for a short time,
and Claude requests ask it to:
[What leaves the user's computer](https://github.com/nooogle/CDS.ScriptChat#what-leaves-the-users-computer).

### Replies cannot load anything

Replies are drawn by [MarkView.Avalonia](https://github.com/Kryptos-FR/MarkView.Avalonia),
which fetches remote images by default. The panel's viewers do not:

- images of every kind are dropped, whether remote, local or embedded (images the
  user attached are drawn separately, from memory);
- only `http` and `https` links are kept, and they open only on a click;
- raw HTML is shown as text.

These are set on the panel's own viewers. `MarkdownViewerDefaults`, and any
viewers of your own, are left alone. If you add app-wide extensions to
`MarkdownViewerDefaults.Extensions`, the panel puts its settings back after them.

**One exception:** an app-wide `FenceRendererExtension` cannot be removed, so it
receives any code block in its language from a reply. Do not register one that
logs, stores or sends what it is given.

### Avalonia's log is filtered, for your whole app

At `Verbose`, Avalonia logs the value of every property set on any control. That
includes replies, prompts, and text typed into a masked key box. At `Warning` it
logs the values in failed bindings. It has one log for the whole process, so
creating a panel puts a filter in front of `Logger.Sink` that affects your app
too:

- `Property` entries are dropped.
- In every other entry, a value that could be content is replaced by its type,
  such as `<System.String>`. This includes exceptions.
- Binding errors keep the control, the property and the path. The message is
  kept only for the two common mistakes whose text has no values in it: a null in
  the path, and a member that does not exist.

There is no switch to turn it off.

**If you set `Logger.Sink` yourself**, do it before creating the panel, as
`LogToTrace` in `BuildAvaloniaApp` does. Replacing it later removes the filter.
The panel puts it back the next time it is used, but until then the rest of your
app is unfiltered, so call this straight afterwards:

```csharp
AvaloniaLogFilter.EnsureInstalled();
```

The filter cannot see content that another library has already built into the
text of its message.

## Known limits

- Text cannot be selected across two turns.
- C# in replies is not coloured.
- A scroll bar inside a reply, under a wide table, cannot be dragged. Use a
  trackpad, a sideways wheel or Shift+wheel. This is
  [a MarkView bug](https://github.com/Kryptos-FR/MarkView.Avalonia/pull/330).
  Scroll bars under diffs are not affected.
- The package needs exactly MarkView.Avalonia 12.5.1, because the privacy
  settings are tested against that version. An app that uses MarkView itself has
  to use the same one.

Builds on **CDS.ScriptChat.Core**, which holds the provider-agnostic
conversation engine and the behaviour behind the panel.

MIT licensed.

Full docs and the design record: [GitHub repo](https://github.com/nooogle/CDS.ScriptChat).

## Credits

Package icon: [Seo and web icons created by Yogi Aprelliyanto — Flaticon](https://www.flaticon.com/free-icons/seo-and-web)
