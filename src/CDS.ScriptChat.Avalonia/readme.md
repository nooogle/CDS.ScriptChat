# CDS.ScriptChat.Avalonia

A drop-in Avalonia script+chat panel: the user talks to an LLM about the C#
script they are editing, and the assistant can propose edits to it. Runs on
Windows and macOS, with the Fluent and Fluent2 themes, light and dark.

```xml
<Window xmlns:chat="using:CDS.ScriptChat.Avalonia" ...>
  <chat:ScriptChatPanel x:Name="ChatPanel" />
</Window>
```

```csharp
ChatPanel.ScriptTextProvider = () => Editor.Text;
ChatPanel.ScriptTextSetter = script => Editor.Text = script;

ChatPanel.Configure(
    new ScriptChatClientOptions { Provider = ScriptChatProvider.Claude, ApiKey = key, ModelId = model },
    ScriptChatSessionOptions.ForHostApi(typeof(ScriptGlobals)));
```

- It reaches the script through those two delegates, so it works with any editor
  control and depends on none.
- There is nothing to add to `App.axaml`: the panel carries its own styles.
- Proposed edits are shown as a diff and applied only when the user accepts.
- Enter sends; Shift+Enter or Ctrl+Enter adds a line. Up and Down recall earlier
  prompts.
- Call `Dispose` when you have finished with the panel. Removing it from the
  window does not do that, because switching tabs removes it too.

> Set `<GenerateDocumentationFile>true</GenerateDocumentationFile>` in your app,
> or `lookup_symbol` returns correct signatures with no documentation.

This version has the chat panel only. The settings and host panels that the
WinForms package has are still to come, so the app supplies the API key itself.

## Privacy

**Bring your own key.** The key goes nowhere except the provider SDK call.
Prompts, scripts and replies are never logged, cached or sent anywhere else.

### Replies cannot load anything

Replies are drawn by [MarkView.Avalonia](https://github.com/Kryptos-FR/MarkView.Avalonia),
which fetches remote images by default. The panel's viewers do not:

- images of every kind are dropped, whether remote, local or embedded;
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
