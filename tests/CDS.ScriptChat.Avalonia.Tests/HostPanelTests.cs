using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

using static CDS.ScriptChat.Avalonia.Tests.SettingsPanelTests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// Covers <see cref="ScriptChatHostPanel"/>: the selector, one conversation per script, the stored
/// key, and the settings window.
/// </summary>
[TestClass]
public sealed class HostPanelTests
{
    private static ScriptChatClientOptions ClaudeOptions => new()
    {
        Provider = ScriptChatProvider.Claude,
        ApiKey = "sk-ant-not-a-real-key",
        ModelId = ScriptChatModels.ClaudeDefault,
    };

    [TestMethod]
    public Task SetTargets_FillsTheSelectorAndSelectsTheFirst() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);

        panel.SetTargets(MakeTarget("A"), MakeTarget("B"), MakeTarget("C"));
        Ui.Settle();

        Selector(panel).ItemCount.Should().Be(3);
        ShownScript(panel).Should().Be("A");
        ((Action)(() => panel.SetTargets(null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => panel.SetTargets())).Should().Throw<ArgumentException>();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ScriptsReplacedOrAdded_AlwaysLeaveTheSelectorOnTheOneInUse() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);

        panel.AddScript("A", () => "script a", _ => { }, typeof(SampleGlobals));
        panel.AddScript("B", () => "script b", _ => { }, typeof(SampleGlobals));
        Ui.Settle();
        ShownScript(panel).Should().Be("A", "adding a second script must not move the user off the first");

        Selector(panel).SelectedIndex = 1;
        panel.AddScript("C", () => "script c", _ => { }, typeof(SampleGlobals));
        Ui.Settle();
        ShownScript(panel).Should().Be("B");
        Chat(panel).ScriptTextProvider!().Should().Be("script b");

        panel.SetTargets(MakeTarget("D"), MakeTarget("E"));
        Ui.Settle();
        ShownScript(panel).Should().Be("D");
        Chat(panel).ScriptTextProvider!().Should().Be("// D");
        return Task.CompletedTask;
    });

    [TestMethod]
    [DataRow(PhysicalKey.Enter)]
    [DataRow(PhysicalKey.Escape)]
    public Task ListClosedAfterMovingInIt_KeepsTheSelectorAndTheConversationInStep(PhysicalKey closeWith) => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"), MakeTarget("B"), MakeTarget("C"));
        Ui.Settle();

        Selector(panel).IsDropDownOpen = true;
        Ui.Settle();
        window.Press(PhysicalKey.ArrowDown);
        window.Press(closeWith);

        Selector(panel).IsDropDownOpen.Should().BeFalse();
        ShownScript(panel).Should().Be(closeWith == PhysicalKey.Enter ? "B" : "A");
        Chat(panel).ScriptTextProvider!().Should().Be($"// {ShownScript(panel)}", "Accept writes to the script the selector names");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Selector_IsSearchedAndReadOutByScriptName() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("Processing"), MakeTarget("Workspace"));
        Ui.Settle();
        var selector = Selector(panel);
        var peer = ControlAutomationPeer.CreatePeerForElement(selector);

        ((IValueProvider)peer).Value.Should().Be("Processing");
        selector.Focus();
        window.KeyTextInput("w");
        Ui.Settle();

        ShownScript(panel).Should().Be("Workspace");
        Chat(panel).ScriptTextProvider!().Should().Be("// Workspace");
        ((IValueProvider)peer).Value.Should().Be("Workspace");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task TwoScriptsWithOneName_CanEachBePicked() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        for (var i = 0; i < 3; i++)
        {
            var script = $"script {i}";
            panel.AddScript("Same", () => script, _ => { }, () => new ScriptChatSessionOptions());
        }

        Ui.Settle();
        foreach (var i in new[] { 1, 2, 0 })
        {
            Selector(panel).IsDropDownOpen = true;
            Ui.Settle();
            window.Click(Selector(panel).ContainerFromIndex(i)!);

            Selector(panel).SelectedIndex.Should().Be(i);
            Chat(panel).ScriptTextProvider!().Should().Be($"script {i}");
        }

        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Configure_BeforeOrAfterAddingScripts_GivesEachAConversation() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);
        var ready = $"Ready · Claude · {ScriptChatModels.ClaudeDefault}";
        NewConversation(panel).IsEffectivelyEnabled.Should().BeFalse();

        panel.SetTargets(MakeTarget("A"), MakeTarget("B"));
        panel.Configure(ClaudeOptions);
        panel.AddScript("C", () => "c", _ => { }, () => new ScriptChatSessionOptions());

        for (var i = 0; i < 3; i++)
        {
            Selector(panel).SelectedIndex = i;
            Ui.Settle();
            Status(panel).Should().Be(ready);
            NewConversation(panel).IsEffectivelyEnabled.Should().BeTrue();
        }

        return Task.CompletedTask;
    });

    [TestMethod]
    public Task SetUnavailable_AppliesToEveryScript() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"), MakeTarget("B"));
        panel.RestartConversations();
        Chat(panel).IsReady.Should().BeFalse();
        panel.Configure(ClaudeOptions);

        panel.SetUnavailable("Switched off.");
        Selector(panel).SelectedIndex = 1;
        Ui.Settle();

        Status(panel).Should().Be("Switched off.");
        Chat(panel).IsReady.Should().BeFalse();
        NewConversation(panel).IsEffectivelyEnabled.Should().BeFalse();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task NewConversation_AffectsOnlyTheSelectedScript() => Ui.RunAsync(() =>
    {
        var started = new List<string>();
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        foreach (var name in new[] { "A", "B" })
        {
            panel.AddScript(name, () => name, _ => { }, () =>
            {
                started.Add(name);
                return new ScriptChatSessionOptions();
            });
        }

        panel.Configure(ClaudeOptions);
        Selector(panel).SelectedIndex = 1;
        started.Clear();
        Ui.Settle();

        window.Click(NewConversation(panel));

        started.Should().Equal("B");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task UseStoredKey_WithAStoredKey_ConfiguresForTheRememberedProvider() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"));
        var store = new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "a-key" };

        panel.UseStoredKey(store, () => new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "gpt-5"), _ => { });
        Ui.Settle();

        store.Loaded.Should().Equal(ScriptChatProvider.OpenAI);
        panel.ApiKeyStore.Should().BeSameAs(store);
        Status(panel).Should().Be("Ready · OpenAI · gpt-5");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task UseStoredKey_WithNoUsableKey_SaysWhatToDo() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"));

        panel.UseStoredKey(new FakeApiKeyStore(), () => null, _ => { });
        Ui.Settle();
        Status(panel).Should().Be("No API key yet. Choose Settings… to enter your own.");

        panel.UseStoredKey(new FakeApiKeyStore { LoadThrows = new UnauthorizedAccessException("denied") }, () => null, _ => { });
        Ui.Settle();
        Status(panel).Should().Be("The stored API key could not be read. Choose Settings… to enter it again.");
        return Task.CompletedTask;
    });

    /// <summary>
    /// Under a name nothing else has, so the user's own keys and settings are never touched.
    /// </summary>
    [TestMethod]
    public Task UseStoredKey_ByApplicationName_UsesThePlatformsOwnStore() => Ui.RunAsync(() =>
    {
        using var app = new KeychainTestApp();
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"));

        panel.UseStoredKey(app.Name);
        Ui.Settle();

        Status(panel).Should().Be("No API key yet. Choose Settings… to enter your own.");
        var store = panel.ApiKeyStore;
        store!.GetType().Name.Should().Be(
            OperatingSystem.IsWindows() ? "DpapiApiKeyStore"
            : OperatingSystem.IsMacOS() ? nameof(KeychainApiKeyStore)
            : nameof(SessionApiKeyStore));

        var settings = OpenSettings(window, panel);
        settings.Settings.Find<Control>("_temporaryKeyNote").IsVisible.Should().Be(store is SessionApiKeyStore);
        settings.Close();

        if (!OperatingSystem.IsWindows())
        {
            store.Save(ScriptChatProvider.Claude, "a-key");
            panel.UseStoredKey(app.Name, () => null, _ => { });
            Status(panel).Should().StartWith("Ready", "asking again must not lose the key");
        }

        return Task.CompletedTask;
    });

    /// <summary>A key saved in the settings is there for the next panel, as after a restart.</summary>
    [TestMethod]
    [OSCondition(OperatingSystems.OSX)]
    public Task KeySavedOnMacOS_OutlivesThePanelUntilForgotten() => Ui.RunAsync(() =>
    {
        using var app = new KeychainTestApp();
        using (var first = new ScriptChatHostPanel())
        {
            var window = Ui.Show(first);
            first.SetTargets(MakeTarget("A"));
            first.UseStoredKey(app.Name, () => null, _ => { });
            var settings = OpenSettings(window, first);
            TypeKey(settings, settings.Settings, "a-key");
            settings.Click(settings.Settings.Find<Button>("_applyButton"));
            settings.Close();
        }

        using var second = new ScriptChatHostPanel();
        var secondWindow = Ui.Show(second);
        second.SetTargets(MakeTarget("A"));
        second.UseStoredKey(app.Name, () => null, _ => { });
        Status(second).Should().StartWith("Ready");

        var secondSettings = OpenSettings(secondWindow, second);
        secondSettings.Click(secondSettings.Settings.Find<Button>("_forgetKeyButton"));
        secondSettings.Close();
        second.ApiKeyStore!.Load(ScriptChatProvider.Claude).Should().BeNull();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task UseStoredKey_InvalidArguments_Throw() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        panel.ApiKeyStore.Should().BeNull();
        var store = new FakeApiKeyStore();

        ((Action)(() => panel.UseStoredKey("  "))).Should().Throw<ArgumentException>();
        ((Action)(() => panel.UseStoredKey(store, "  "))).Should().Throw<ArgumentException>();
        ((Action)(() => panel.UseStoredKey((IApiKeyStore)null!, "app"))).Should().Throw<ArgumentNullException>();
        ((Action)(() => panel.UseStoredKey((IApiKeyStore)null!, () => null, _ => { }))).Should().Throw<ArgumentNullException>();
        ((Action)(() => panel.UseStoredKey(store, null!, _ => { }))).Should().Throw<ArgumentNullException>();
        ((Action)(() => panel.UseStoredKey(store, () => null, null!))).Should().Throw<ArgumentNullException>();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Settings_WithoutUseStoredKey_OnlyRaisesTheEvent() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        var raised = 0;
        panel.SettingsRequested += (_, _) => raised++;

        window.Click(panel.Find<Button>("_settingsButton"));

        raised.Should().Be(1);
        window.OwnedWindows.Should().BeEmpty();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Settings_KeyEnteredAndApplied_StartsTheChatAndIsThereNextTime() => Ui.RunAsync(() =>
    {
        ScriptChatProviderPreference? saved = null;
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"));
        panel.UseStoredKey(new SessionApiKeyStore(), () => saved, preference => saved = preference);

        var settings = OpenSettings(window, panel);
        settings.Settings.Shows("only kept in memory").Should().BeTrue();
        PickNext(settings, Provider(settings.Settings));
        TypeModel(settings, settings.Settings, "my-model");
        TypeKey(settings, settings.Settings, "typed-key");
        settings.Click(settings.Find<Button>("_applyButton"));
        settings.Click(settings.Find<Button>("_closeButton"));

        window.OwnedWindows.Should().BeEmpty();
        Status(panel).Should().Be("Ready · OpenAI · my-model");
        saved.Should().Be(new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "my-model"));

        var reopened = OpenSettings(window, panel);
        Shown(reopened).Should().Be((ScriptChatProvider.OpenAI, "my-model", "typed-key"));
        reopened.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Settings_ClosedWithoutApplying_ReopenAsTheyWere() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.UseStoredKey(
            new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "stored-key" },
            () => new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "remembered-model"),
            _ => { });

        var settings = OpenSettings(window, panel);
        Shown(settings).Should().Be((ScriptChatProvider.OpenAI, "remembered-model", "stored-key"));
        TypeModel(settings, settings.Settings, "typed-model");
        TypeKey(settings, settings.Settings, "typed-key");

        // Only pressed, because the window has gone by the time the key comes up.
        settings.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Ui.Settle();
        window.OwnedWindows.Should().BeEmpty("Escape closes it");

        var reopened = OpenSettings(window, panel);
        Shown(reopened).Should().Be((ScriptChatProvider.OpenAI, "remembered-model", "stored-key"));
        reopened.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Settings_AreModalAndWorkFromTheKeyboard(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, () =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.UseStoredKey(new FakeApiKeyStore(), () => null, _ => { });

        var settings = OpenSettings(window, panel);

        settings.IsDialog.Should().BeTrue();
        settings.Owner.Should().BeSameAs(window);
        settings.WindowStartupLocation.Should().Be(WindowStartupLocation.CenterOwner);

        var visited = new List<string?>();
        for (var i = 0; i < 7; i++)
        {
            settings.Press(PhysicalKey.Tab);
            var focused = (Control?)settings.FocusManager!.GetFocusedElement();
            visited.Add(focused?.Name + (focused?.TemplatedParent is Control parent ? "<" + parent.Name : null));
        }

        visited.Should().Equal(
            "_providerComboBox",
            "PART_EditableTextBox<_modelComboBox",
            "_apiKeyTextBox",
            "_applyButton",
            "_testButton",
            "_forgetKeyButton",
            "_closeButton");
        settings.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Settings_AfterTheStoreThrew_StillOpen() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        var store = new FakeApiKeyStore { LoadThrows = new NotSupportedException("no store here") };

        panel.UseStoredKey(store, () => null, _ => { });
        Status(panel).Should().StartWith("The stored API key could not be read.");

        var settings = OpenSettings(window, panel);
        settings.Settings.Find<TextBlock>("_statusText").Text.Should().Be("Could not read the stored key. Enter it again.");
        settings.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Settings_FollowTheThemeThePanelIsIn() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatHostPanel();
        var scope = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = panel };
        var window = Ui.Show(scope);
        panel.UseStoredKey(new FakeApiKeyStore(), () => null, _ => { });

        var settings = OpenSettings(window, panel);
        settings.ActualThemeVariant.Should().Be(ThemeVariant.Dark);
        scope.RequestedThemeVariant = ThemeVariant.Light;
        settings.ActualThemeVariant.Should().Be(ThemeVariant.Light);
        settings.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task TabChange_KeepsTheConversationsAndTheScriptSelected() => Ui.RunAsync(async () =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"), MakeTarget("B"));
        panel.Configure(ClaudeOptions);
        Selector(panel).SelectedIndex = 1;

        // In place of the real client, which would use the internet.
        Chat(panel).AttachSession(new ScriptChatSession(new FakeChatClient(FakeChatClient.Text("An answer."))));
        Chat(panel).Controller.InputText = "A question";
        await Chat(panel).Controller.SendAsync();

        window.Content = null;
        Ui.Settle();
        window.Content = panel;
        Ui.Settle();

        ShownScript(panel).Should().Be("B");
        Chat(panel).ScriptTextProvider!().Should().Be("// B");
        Chat(panel).IsReady.Should().BeTrue();
        panel.Shows("An answer.").Should().BeTrue();
    });

    [TestMethod]
    public Task Dispose_WithTheSettingsOpen_ClosesThemAndDisconnects() => Ui.RunAsync(() =>
    {
        var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(MakeTarget("A"));
        panel.UseStoredKey(new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" }, () => null, _ => { });
        OpenSettings(window, panel);

        panel.Dispose();
        Ui.Settle();

        window.OwnedWindows.Should().BeEmpty();
        panel.Find<Button>("_settingsButton").IsEffectivelyEnabled.Should().BeFalse();
        panel.Find<Button>("_sendButton").IsEffectivelyEnabled.Should().BeFalse();
        ((Action)panel.Dispose).Should().NotThrow("disposing twice is allowed");
        return Task.CompletedTask;
    });

    internal static ScriptChatSettingsWindow OpenSettings(Window window, ScriptChatHostPanel panel)
    {
        window.Click(panel.Find<Button>("_settingsButton"));
        return window.OwnedWindows.OfType<ScriptChatSettingsWindow>().Single();
    }

    internal static ScriptChatTarget MakeTarget(string name) => new()
    {
        DisplayName = name,
        ScriptTextProvider = () => $"// {name}",
        ScriptTextSetter = _ => { },
        CreateSessionOptions = () => new ScriptChatSessionOptions(),
    };

    private static (object? Provider, string? Model, string? ApiKey) Shown(ScriptChatSettingsWindow window) =>
        (Provider(window.Settings).SelectedItem, Model(window.Settings).Text, Key(window.Settings).Text);

    private static ComboBox Selector(ScriptChatHostPanel panel) => panel.Find<ComboBox>("_targetSelector");

    private static Button NewConversation(ScriptChatHostPanel panel) => panel.Find<Button>("_newConversationButton");

    private static ScriptChatPanel Chat(ScriptChatHostPanel panel) => panel.Find<ScriptChatPanel>("_chatPanel");

    private static string Status(ScriptChatHostPanel panel) => Chat(panel).Find<TextBlock>("_statusText").Text ?? "";

    /// <summary>What the closed selector reads, as drawn.</summary>
    private static string? ShownScript(ScriptChatHostPanel panel) =>
        Selector(panel).All<TextBlock>().Single(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Text;
}
