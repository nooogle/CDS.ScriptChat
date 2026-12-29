using System.Reflection;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Logging;
using Avalonia.Platform.Storage;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// Nothing from a conversation, a script or a key box reaches Avalonia's log, even for a host that
/// logs every area at every level (D17, D33).
/// </summary>
[TestClass]
public sealed class AvaloniaLogFilterTests
{
    private const string Marker = "zebra";

    private static IEnumerable<string> Areas =>
        typeof(LogArea).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!);

    /// <summary>The control: without the filter, Avalonia does log all of this.</summary>
    [TestMethod]
    public Task NoFilter_WithATypedKeyAndABindingError_DoesLeak() => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;

        TypeIntoAMaskedBox();
        sink.LinesWith(Marker).Should().Contain(l => l.StartsWith("Verbose Property"));
        sink.Clear();

        CauseBindingErrors();
        sink.LinesWith(Marker).Should().Contain(l => l.StartsWith("Warning Binding"));
        return Task.CompletedTask;
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Panel_ThroughAWholeConversation_LogsNoContent(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        using var harness = PanelHarness.With(
        [
            FakeChatClient.Text($"{Marker} **bold**\n\n```csharp\nvar {Marker} = 1;\n```\n\n| {Marker} | b |\n|---|---|\n| {Marker} | [l](https://{Marker}.com) |"),
            // Nested deeper than Markdig allows, so that the parser throws and MarkView logs it.
            FakeChatClient.Text(new string('>', 200) + " " + Marker),
            .. PanelHarness.ProposeEdit($"var {Marker} = 2;", Marker, Marker),
        ]);
        harness.Panel.ScriptTextSetter = _ => throw new InvalidOperationException(Marker);
        harness.Panel.ReadyStatus = Marker;

        // A file name is content too, and so is what the system says when a file cannot be read.
        using var folder = new TemporaryFolder();
        var file = await folder.AddAsync(harness.Window, $"{Marker}.png", Pictures.Png(30, 20));
        harness.Panel.FilePicker = () => throw new IOException(Marker);
        harness.Window.Click(harness.Panel.Find<Button>("_attachButton"));
        await Ui.WaitUntilAsync(() => harness.Status.Contains(Marker, StringComparison.Ordinal));
        harness.Panel.FilePicker = () => Task.FromResult<IReadOnlyList<IStorageItem>>([file]);
        harness.Window.Click(harness.Panel.Find<Button>("_attachButton"));
        await Ui.WaitUntilAsync(() => harness.Panel.Controller.Attachments.Count == 1);

        await harness.AskAsync($"{Marker} one");
        await harness.AskAsync($"{Marker} two");
        harness.Window.Press(PhysicalKey.ArrowUp);
        harness.Window.Press(PhysicalKey.A, Ui.CommandKey);
        await harness.Window.Clipboard!.SetTextAsync($"{Marker} pasted");
        harness.Window.Press(PhysicalKey.V, Ui.CommandKey);
        await Ui.WaitUntilAsync(() => harness.Input.Text == $"{Marker} pasted");
        await harness.AskAsync("!");
        harness.Window.Click(harness.Accept);
        harness.Window.Click(harness.Reject);
        TestApp.UseTheme(fluent2, !dark);
        Ui.Settle();
        await harness.AskAsync($"{Marker} fails");
        TypeIntoAMaskedBox();

        harness.Entries.Should().HaveCount(8);
        sink.LinesWith(Marker).Should().BeEmpty();

        // The controls: the host's sink is still being used, and by MarkView too.
        sink.Lines.Should().Contain(l => l.StartsWith("Verbose Layout"));
        sink.Lines.Should().Contain(l => l.Contains("The Markdown could not be parsed"));
    });

    [TestMethod]
    public Task ImageWindow_OpenedReadAndCopied_LogsNoContent() => Ui.RunAsync(async () =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        using var harness = PanelHarness.WithReplies(1);
        harness.Panel.Controller.AttachImage(new ScriptChatImage(Pictures.Png(300, 200), "image/png")
        {
            Description = string.Concat(Enumerable.Repeat($"{Marker} ", 500)),
        });
        Ui.Settle();

        harness.Window.Click(harness.Panel.Find<Button>("_openButton"));
        var window = harness.Window.OwnedWindows.OfType<AttachedImageWindow>().Single();
        await Ui.WaitUntilAsync(() => window.Find<Button>("_fitButton").IsEnabled);
        window.Press(PhysicalKey.PageDown);
        window.Press(PhysicalKey.A, Ui.CommandKey);
        window.Press(PhysicalKey.C, Ui.CommandKey);
        window.Click(window.Find<Button>("_actualSizeButton"));
        (await window.Clipboard!.TryGetTextAsync()).Should().Contain(Marker);
        window.Close();
        Ui.Settle();

        sink.LinesWith(Marker).Should().BeEmpty();
        sink.Lines.Should().NotContain(l => l.Contains(" Property "));
        sink.Lines.Should().Contain(l => l.StartsWith("Verbose Layout"), "the host's sink is still in use");
    });

    [TestMethod]
    public Task Panel_BeingCreated_LogsNoPropertyValues() => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;

        using var panel = new ScriptChatPanel();

        sink.Lines.Should().NotContain(l => l.Contains(" Property "));
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task BindingErrors_AtWarning_KeepTheirPathButNotTheValue() => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        AvaloniaLogFilter.EnsureInstalled();

        CauseBindingErrors();

        sink.LinesWith(Marker).Should().BeEmpty();
        sink.Lines.Should().Contain(l => l.StartsWith("Warning Binding") && l.Contains("Width | Secret | <System.String>"));
        sink.Lines.Should().Contain(l => l.Contains("Could not find a matching property accessor for 'Missing'"));
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task AnyAreaAndLevel_GivenContent_PassesOnOnlyItsType() => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        AvaloniaLogFilter.EnsureInstalled();

        foreach (var area in Areas.Append("SomeLaterArea"))
        {
            foreach (var level in Enum.GetValues<LogEventLevel>())
            {
                // Straight to the sink, as a caller that never asked IsEnabled would.
                Logger.Sink.Log(level, area, new Secretive(Marker), "Failed: {Error}", new InvalidOperationException(Marker));
                Logger.Sink.Log(level, area, null, "An error occurred binding {Property} to {Expression}: {Message}", "P", "E", Marker);
                Logger.Sink.Log(level, area, null, "{A} {B} {C}", Marker, Marker[0], new Secretive(Marker));
            }
        }

        sink.LinesWith(Marker).Should().BeEmpty();
        sink.LinesWith("| z").Should().BeEmpty();
        sink.LinesWith("<System.InvalidOperationException>").Should().NotBeEmpty();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task SafeValues_Always_ReachTheHostUnchanged() => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        AvaloniaLogFilter.EnsureInstalled();

        Logger.TryGet(LogEventLevel.Information, LogArea.Layout)?.Log(null, "{A} {B} {C}", 42, new Size(1, 2), LogEventLevel.Error);

        sink.Lines.Should().ContainSingle(l => l.EndsWith("| 42 | 1, 2 | Error"));
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task EnsureInstalled_Repeatedly_InstallsOneFilter() => Ui.RunAsync(() =>
    {
        Logger.Sink = new CapturingSink();
        AvaloniaLogFilter.EnsureInstalled();
        var installed = Logger.Sink;

        AvaloniaLogFilter.EnsureInstalled();
        using var one = new ScriptChatPanel();
        using var two = new ScriptChatPanel();

        installed.Should().BeOfType<ContentFilteringLogSink>();
        Logger.Sink.Should().BeSameAs(installed);
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task EnsureInstalled_WhenAvaloniaIsNotLogging_LeavesItOff() => Ui.RunAsync(() =>
    {
        AvaloniaLogFilter.EnsureInstalled();

        Logger.Sink.Should().BeNull();
        return Task.CompletedTask;
    });

    [TestMethod]
    [DataRow("typing")]
    [DataRow("paste")]
    [DataRow("reply")]
    [DataRow("recall")]
    [DataRow("reattach")]
    [DataRow("attach")]
    [DataRow("open")]
    public Task SinkReplacedLater_BeforeTheNextUse_IsFilteredInTime(string use) => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        using var harness = use == "reply" ? PanelHarness.With(held) : PanelHarness.WithReplies(1);
        harness.Input.Focus();
        if (use == "reply")
        {
            harness.Window.KeyTextInput("hello");
            harness.Window.Press(PhysicalKey.Enter);
        }
        else
        {
            await harness.AskAsync($"{Marker} earlier");
        }

        await harness.Window.Clipboard!.SetTextAsync(Marker);
        var described = new ScriptChatImage(Pictures.Png(30, 20), "image/png") { Description = Marker };
        var sink = new CapturingSink();
        Logger.Sink = sink;

        switch (use)
        {
            case "typing":
                harness.Window.KeyTextInput(Marker);
                break;
            case "paste":
                harness.Input.Paste();
                await Ui.WaitUntilAsync(() => harness.Input.Text == Marker);
                break;
            case "reply":
                held.Release(FakeChatClient.Text(Marker));
                await Ui.WaitUntilAsync(() => harness.Entries.Count == 2);
                break;
            case "recall":
                harness.Window.Press(PhysicalKey.ArrowUp);
                harness.Input.Text.Should().Contain(Marker);
                break;
            case "reattach":
                harness.Window.Content = null;
                harness.Window.Content = harness.Panel;
                break;
            case "attach":
                harness.Panel.Controller.AttachImage(described);
                break;
            case "open":
                harness.Panel.OpenImage(described);
                break;
        }

        Ui.Settle();
        Logger.Sink.Should().BeOfType<ContentFilteringLogSink>();
        sink.LinesWith(Marker).Should().BeEmpty();
    });

    private static void TypeIntoAMaskedBox()
    {
        var box = new TextBox { PasswordChar = '*' };
        var window = Ui.Show(box);
        box.Focus();
        window.KeyTextInput(Marker);
        Ui.Settle();
        window.Close();
    }

    private static void CauseBindingErrors()
    {
        var source = new Source { Secret = Marker };
        var converted = new Border { DataContext = source };
        converted.Bind(Border.WidthProperty, new ReflectionBinding(nameof(Source.Secret)));
        var missing = new TextBlock { DataContext = source };
        missing.Bind(TextBlock.TextProperty, new ReflectionBinding("Missing"));

        var window = Ui.Show(new StackPanel { Children = { converted, missing } });
        window.Close();
    }

    /// <summary>A record, so that its generated ToString prints the value.</summary>
    private sealed record Secretive(string Value);

    private sealed class Source
    {
        public string Secret { get; init; } = "";
    }
}
