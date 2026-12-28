using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Logging;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using static CDS.ScriptChat.Avalonia.Tests.SettingsPanelTests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// An API key goes to the key store and the provider and nowhere else: not to a log, a message,
/// the clipboard, or a control that nobody is looking at (D3, D17).
/// </summary>
[TestClass]
public sealed class KeyPrivacyTests
{
    private const string Marker = "zebra";

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task KeyTypedPastedStoredAndRejected_ReachesNoLogOrMessage(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;
        using var logs = new CapturingLoggerProvider();
        using var panel = new ScriptChatHostPanel { LoggerFactory = logs };
        var window = Ui.Show(panel);
        panel.SetTargets(HostPanelTests.MakeTarget("A"));
        panel.UseStoredKey(new FakeApiKeyStore { [ScriptChatProvider.Claude] = $"{Marker}-stored" }, () => null, _ => { });

        var settingsWindow = HostPanelTests.OpenSettings(window, panel);
        var settings = settingsWindow.Settings;
        var statuses = new List<string>();
        settings.Controller.PropertyChanged += (_, _) => statuses.Add(settings.Controller.StatusText);
        settings.Controller.ClientFactory = (options, _) => QuotingProvider.CreateClient(options.Provider);
        Key(settings).Text.Should().Be($"{Marker}-stored");

        TypeKey(settingsWindow, settings, $"{Marker}-typed");
        settingsWindow.Click(settings.Find<Button>("_testButton"));
        await Ui.WaitUntilAsync(() => Status(settings).StartsWith("Connection failed"));
        settingsWindow.Click(settings.Find<Button>("_applyButton"));
        await PasteAsync(settingsWindow, Key(settings), $"{Marker}-pasted");
        settingsWindow.Click(settings.Find<Button>("_applyButton"));
        PickNext(settingsWindow, Provider(settings));
        TypeKey(settingsWindow, settings, $"{Marker}-other");
        TestApp.UseTheme(fluent2, !dark);
        Ui.Settle();
        settingsWindow.Click(settings.Find<Button>("_forgetKeyButton"));
        settingsWindow.Close();
        Ui.Settle();

        string[] secrets = [Marker, QuotingProvider.Quoted];
        foreach (var secret in secrets)
        {
            sink.LinesWith(secret).Should().BeEmpty();
            logs.Entries.Should().NotContain(e => e.ToString().Contains(secret));
            statuses.Should().NotContain(s => s.Contains(secret));
            panel.Shows(secret).Should().BeFalse();
        }

        // The controls: all three were really being recorded.
        sink.Lines.Should().Contain(l => l.StartsWith("Verbose Layout"));
        logs.Entries.Should().Contain(e => e.EventId.Name == "ConnectionTestFailed");
        statuses.Should().Contain("Connection failed: The provider rejected the API key.");
    });

    [TestMethod]
    [DataRow("typing")]
    [DataRow("paste")]
    [DataRow("deleting")]
    [DataRow("stored key")]
    [DataRow("reattach")]
    [DataRow("dispose")]
    public Task SinkReplacedLater_BeforeTheKeyIsNextUsed_IsFilteredInTime(string use) => Ui.RunAsync(async () =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        TypeKey(window, panel, $"{Marker} earlier");
        await window.Clipboard!.SetTextAsync(Marker);
        var sink = new CapturingSink();
        Logger.Sink = sink;

        switch (use)
        {
            case "typing":
                window.KeyTextInput(Marker);
                break;
            case "paste":
                Key(panel).Paste();
                await Ui.WaitUntilAsync(() => Key(panel).Text!.EndsWith("earlier" + Marker));
                break;
            case "deleting":
                window.Press(PhysicalKey.Backspace);
                Key(panel).Text.Should().Be($"{Marker} earlie");
                break;
            case "stored key":
                panel.KeyStore = new FakeApiKeyStore { [ScriptChatProvider.Claude] = Marker };
                Key(panel).Text.Should().Be(Marker);
                break;
            case "reattach":
                window.Content = null;
                window.Content = panel;
                break;
            case "dispose":
                panel.Dispose();
                break;
        }

        Ui.Settle();
        Logger.Sink.Should().BeOfType<ContentFilteringLogSink>();
        sink.LinesWith(Marker).Should().BeEmpty();
    });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Panel_BeingCreated_LogsNoPropertyValues(bool host) => Ui.RunAsync(() =>
    {
        var sink = new CapturingSink();
        Logger.Sink = sink;

        using IDisposable panel = host ? new ScriptChatHostPanel() : new ScriptChatSettingsPanel();

        sink.Lines.Should().NotContain(l => l.Contains(" Property "));
        return Task.CompletedTask;
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task KeyBox_NeverGivesTheKeyBack(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        var box = Key(panel);
        await window.Clipboard!.SetTextAsync("untouched");
        TypeKey(window, panel, Marker);

        window.Press(PhysicalKey.A, Ui.CommandKey);
        window.Press(PhysicalKey.C, Ui.CommandKey);
        window.Press(PhysicalKey.X, Ui.CommandKey);
        (await window.Clipboard!.TryGetTextAsync()).Should().Be("untouched");
        box.Text.Should().Be(Marker, "a key that cannot be copied must not be cut either");

        var peer = (IValueProvider)ControlAutomationPeer.CreatePeerForElement(box);
        peer.Value.Should().NotContain(Marker);
        panel.Shows(Marker).Should().BeFalse();

        window.Press(PhysicalKey.Backspace);
        box.Text.Should().BeNullOrEmpty();
        window.Press(PhysicalKey.Z, Ui.CommandKey);
        box.Text.Should().BeNullOrEmpty("undo would bring a deleted key back");
    });

    [TestMethod]
    public Task SettingsClosed_LeavesNoKeyInTheControls() => Ui.RunAsync(() =>
    {
        var store = new FakeApiKeyStore { [ScriptChatProvider.Claude] = Marker };
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.UseStoredKey(store, () => null, _ => { });
        var settingsWindow = HostPanelTests.OpenSettings(window, panel);
        var settings = settingsWindow.Settings;
        var box = Key(settings);
        box.Text.Should().Be(Marker);
        store.Loaded.Clear();

        settingsWindow.Close();

        box.Text.Should().BeNullOrEmpty();
        settings.Controller.ApiKey.Should().BeEmpty();
        store.Loaded.Should().BeEmpty("closing must not read the key again");
        store.Load(ScriptChatProvider.Claude).Should().Be(Marker, "closing must not remove it either");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Dispose_WithAKeyAppliedButNotStored_ForgetsItWhicheverProviderIsShown() => Ui.RunAsync(() =>
    {
        var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        var box = Key(panel);
        TypeKey(window, panel, Marker);
        window.Click(panel.Find<Button>("_applyButton"));
        PickNext(window, Provider(panel));

        panel.Dispose();

        box.Text.Should().BeNullOrEmpty();
        panel.DiscardChanges();
        panel.HasApiKey.Should().BeFalse();
        return Task.CompletedTask;
    });

    /// <summary>
    /// Hiding a window, as an app that minimises to the tray does, hides its dialogues without
    /// closing them.
    /// </summary>
    [TestMethod]
    public Task HostWindowHidden_WithTheSettingsOpen_ClosesThemAndTheyOpenAgain() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.UseStoredKey(new FakeApiKeyStore { [ScriptChatProvider.Claude] = Marker }, () => null, _ => { });
        var box = Key(HostPanelTests.OpenSettings(window, panel).Settings);
        box.Text.Should().Be(Marker);

        window.Hide();
        Ui.Settle();
        box.Text.Should().BeNullOrEmpty();
        window.Show();
        Ui.Settle();

        var reopened = HostPanelTests.OpenSettings(window, panel);
        reopened.IsVisible.Should().BeTrue();
        Key(reopened.Settings).Text.Should().Be(Marker);
        reopened.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Dispose_WithAKeyAppliedButNotStored_AsksNoProviderForItsModels(bool anotherProviderShown) => Ui.RunAsync(() =>
    {
        var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        var fetches = new List<CancellationToken>();
        panel.Controller.ModelListSource = (_, _, cancellation) =>
        {
            fetches.Add(cancellation);
            return new TaskCompletionSource<IReadOnlyList<ScriptChatModelInfo>>().Task;
        };
        TypeKey(window, panel, Marker);
        window.Click(panel.Find<Button>("_applyButton"));
        if (anotherProviderShown)
        {
            PickNext(window, Provider(panel));
        }

        fetches.Should().ContainSingle();

        panel.Dispose();

        fetches.Should().ContainSingle().Which.IsCancellationRequested.Should().BeTrue();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task HostPanelDisposed_ForgetsAKeyHeldInMemory() => Ui.RunAsync(() =>
    {
        var panel = new ScriptChatHostPanel();
        panel.SessionKeyStore.Save(ScriptChatProvider.Claude, Marker);

        panel.Dispose();

        panel.SessionKeyStore.Load(ScriptChatProvider.Claude).Should().BeNull();
        return Task.CompletedTask;
    });

    private static async Task PasteAsync(Window window, TextBox box, string text)
    {
        await window.Clipboard!.SetTextAsync(text);
        box.Focus();
        box.SelectAll();
        window.Press(PhysicalKey.V, Ui.CommandKey);
        await Ui.WaitUntilAsync(() => box.Text == text);
    }
}
