# Sample — adding AI script chat to an ordinary app

A widget inspection station with a C# script editor. It exists to show what adopting
`CDS.ScriptChat` actually costs in an app that was not built around it. This one is WinForms; there is
an [Avalonia version](../CDS.ScriptChat.Avalonia.SampleApp/readme.md) for Windows and macOS.

**The whole integration is two calls**, plus one line [to offer an image](#asking-about-an-image), in `MainForm.InitializeChat`:

```csharp
_chatPanel.AddScript(
    name:  "Inspection",
    read:  () => _scriptTextBox.Text,
    write: script => _scriptTextBox.Text = script,
    api:   typeof(ScriptGlobals));

_chatPanel.UseStoredKey("CDS.ScriptChat.SampleApp");
```

Everything else in the sample is the app's own business — running the script, showing its output.

## What those two calls do

`AddScript` takes **one** type, `ScriptGlobals`, and uses it twice:

- **The orientation index.** Reflection over the type produces the list of what a script can
  reach, which goes into the system prompt. It cannot fall behind the code.
- **`lookup_symbol`.** A metadata-only compilation over this assembly answers the assistant's
  questions with real signatures and the XML documentation on `InspectionApi`.

Because both come from the same type, what the assistant is told exists and what it can ask about
cannot drift apart.

`UseStoredKey` handles the whole API-key story: loading the user's key at startup, opening the
settings dialogue when they ask for it, and remembering the provider and model they chose. The key
is encrypted under the current Windows account and never leaves the provider SDK call.

## Asking about an image

The picture above the output shows the parts on the fixture, with two out of tolerance in red. The
sample offers it to the chat, which adds the **Attach current image** button:

```csharp
_chatPanel.HostImageProvider = () => new ScriptChatImage(_fixtureView.ToPng(), "image/png")
{
    Description = "The parts on the fixture, as this app draws them. It is a diagram and not a photo.",
};
```

`Description` is sent to the model with the image, and the user sees it too. Press the button, then
ask:

> *Which parts are out of tolerance in this picture, and would the script catch them?*

You can also attach your own image with **Attach image…** or by pasting it. An attached image goes to
the AI provider again with every later message until you start a new conversation. See
[What leaves the user's computer](../../README.md#what-leaves-the-users-computer).

## Two things to copy into your own app

**Set `GenerateDocumentationFile`.** Roslyn only finds an assembly's documentation when the `.xml`
is deployed beside the `.dll`. Without it every lookup returns a correct signature with no prose —
which looks fine, and is not. See the note in the `.csproj`.

**Write XML doc comments on your API.** They are what `lookup_symbol` hands back, and they are the
difference between an assistant that writes correct scripts and one that guesses plausibly.

## Optional: `scriptchat.context.md`

Deployed beside the executable and picked up automatically. It carries the prose the generated
index cannot — *why* these scripts exist, and the conventions a change should keep to. Delete it
and the assistant still works; it just knows less.

## Running it

Bring your own key — nothing ships with the sample. Build and run, then use the chat panel's
**Settings** button to choose a provider and enter a key. Then try asking:

> *Log how far out of tolerance each failing part is.*

The assistant proposes a change, you see it as a diff, and nothing touches the editor until you
click **Accept**.
