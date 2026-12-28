# Sample: adding AI script chat to an Avalonia app

The cross-platform version of the [WinForms sample](../CDS.ScriptChat.SampleApp/readme.md): the same
widget inspection station and the same API, in an app that runs on Windows and macOS.

```
dotnet run --project samples/CDS.ScriptChat.Avalonia.SampleApp
```

**The whole integration is one element and two calls**, in `MainWindow`:

```xml
<chat:ScriptChatHostPanel x:Name="_chatPanel" />
```

```csharp
_chatPanel.AddScript(
    name:  "Inspection",
    read:  () => _scriptEditor.Script,
    write: script => _scriptEditor.Script = script,
    api:   typeof(ScriptGlobals));

_chatPanel.UseStoredKey("CDS.ScriptChat.SampleApp");
```

The script editor is `CDS.CSharpScript2.AvaloniaEditor`, which is this app's choice. The chat panel
reaches the script only through those two delegates, so any editor will do.

Bring your own key: choose **Settings…** in the chat panel. The key is kept in the Keychain on macOS
and encrypted for your account on Windows. Then try asking:

> *Log how far out of tolerance each failing part is.*

You see the change as a diff, and nothing touches the editor until you accept it. Press **Run** to see
the result. On macOS, F5 may need the fn key.

What `AddScript` does with `ScriptGlobals`, and the two things to copy into your own app, are explained
in the [WinForms sample's readme](../CDS.ScriptChat.SampleApp/readme.md).
