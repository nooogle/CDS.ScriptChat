# Avalonia Markdown trial

Milestone 5, step 1: can MarkView.Avalonia show replies in the Avalonia chat panel? This code is
not in the solution, not packed and not built by CI. Delete it once the decision is recorded.

Run from this folder, on Windows or macOS:

```
dotnet run -c Release                            # a window to try by hand; links are shown, never opened
dotnet run -c Release -- --check privacy         # network, images, links, logging, disk
dotnet run -c Release -- --check ui              # selection, copying, wheel, tables, themes
dotnet run -c Release -- --check long            # 100 and 300 turns
dotnet run -c Release -- --shots <folder>        # screenshots
```

Two checks are expected to fail:

- `no reply text in Avalonia's log at Verbose`: Avalonia itself logs every property value at that level.
- `dragging the table's scroll bar scrolls it`: a MarkView bug, discussed in its pull request 330.
