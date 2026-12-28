using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Covers <see cref="ScriptChatSettingsPanel"/>, driven through its controls.</summary>
[TestClass]
public sealed class SettingsPanelTests
{
    [TestMethod]
    public Task Shown_WithNothingSet_OffersClaudeItsDefaultModelAndNoKey() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        Ui.Show(panel);

        panel.SelectedProvider.Should().Be(ScriptChatProvider.Claude);
        panel.SelectedModelId.Should().Be(ScriptChatModels.ClaudeDefault);
        panel.HasApiKey.Should().BeFalse();
        Provider(panel).SelectedItem.Should().Be(ScriptChatProvider.Claude);
        Provider(panel).Items.Should().Equal(Enum.GetValues<ScriptChatProvider>().Cast<object?>());
        Model(panel).Text.Should().Be(ScriptChatModels.ClaudeDefault);
        Models(panel).Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.Claude));
        ((Action)(() => panel.BuildClientOptions())).Should().Throw<InvalidOperationException>().WithMessage("*API key*");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task KeyStore_WithAStoredKey_ShowsItMasked() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        Ui.Show(panel);

        panel.KeyStore = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "sk-ant-stored" };
        Ui.Settle();

        panel.BuildClientOptions().ApiKey.Should().Be("sk-ant-stored");
        Key(panel).Text.Should().Be("sk-ant-stored");
        panel.Shows("sk-ant").Should().BeFalse();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Apply_WithATypedKeyAndModel_StoresTheKeyAndRaisesTheEvent() => Ui.RunAsync(() =>
    {
        var store = new FakeApiKeyStore();
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };
        var window = Ui.Show(panel);
        ScriptChatClientOptions? applied = null;
        panel.ConfigurationApplied += (_, e) => applied = e.ClientOptions;

        TypeModel(window, panel, "my-own-model");
        TypeKey(window, panel, "sk-ant-typed-in");
        window.Click(panel.Find<Button>("_applyButton"));

        store.Load(ScriptChatProvider.Claude).Should().Be("sk-ant-typed-in");
        applied!.ApiKey.Should().Be("sk-ant-typed-in");
        applied.ModelId.Should().Be("my-own-model");
        Status(panel).Should().Be("Applied Claude · my-own-model.");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Apply_WithNoKey_SaysSoAndRaisesNothing() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        var raised = false;
        panel.ConfigurationApplied += (_, _) => raised = true;

        window.Click(panel.Find<Button>("_applyButton"));

        raised.Should().BeFalse();
        Status(panel).Should().Be("No API key has been entered.");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Apply_WhenTheStoreFails_DoesNotClaimTheKeyWasStored() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel { KeyStore = new FakeApiKeyStore { SaveThrows = new IOException("disk full") } };
        var window = Ui.Show(panel);
        var raised = false;
        panel.ConfigurationApplied += (_, _) => raised = true;

        TypeKey(window, panel, "a-key");
        window.Click(panel.Find<Button>("_applyButton"));

        raised.Should().BeFalse();
        Status(panel).Should().Be("Could not store the key, so it was not applied. The key store failed. A key stored earlier may have been removed.");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ForgetKey_ClearsTheBoxAndTheStore() => Ui.RunAsync(() =>
    {
        var store = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "sk-ant-stored" };
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };
        var window = Ui.Show(panel);

        window.Click(panel.Find<Button>("_forgetKeyButton"));

        Key(panel).Text.Should().BeNullOrEmpty();
        panel.HasApiKey.Should().BeFalse();
        store.Load(ScriptChatProvider.Claude).Should().BeNull();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ProviderPicked_SwapsTheModelsAndTheKey() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel
        {
            KeyStore = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "claude-key", [ScriptChatProvider.OpenAI] = "openai-key" },
        };
        var window = Ui.Show(panel);

        PickNext(window, Provider(panel));

        panel.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        Models(panel).Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.OpenAI));
        Model(panel).Text.Should().Be(ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI));
        panel.SelectedModelId.Should().Be(ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI));
        Key(panel).Text.Should().Be("openai-key");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ProviderPicked_WithNoStore_ClearsTheKeyAndNeverSendsItToTheNewProvider() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var asked = new List<ScriptChatProvider>();
        panel.Controller.ModelListSource = (provider, _, _) =>
        {
            asked.Add(provider);
            return Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]);
        };
        var window = Ui.Show(panel);
        TypeKey(window, panel, "sk-ant-typed-in");

        PickNext(window, Provider(panel));

        panel.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        Key(panel).Text.Should().BeNullOrEmpty();
        asked.Should().NotContain(ScriptChatProvider.OpenAI);
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ModelPicked_IsTheOneApplied() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel { KeyStore = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" } };
        var window = Ui.Show(panel);
        var before = panel.SelectedModelId;

        PickModel(window, panel, index: 1);

        panel.SelectedModelId.Should().NotBe(before).And.Be(Model(panel).Text);
        ScriptChatModels.ForProvider(ScriptChatProvider.Claude).Should().Contain(panel.SelectedModelId);
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task ModelsFetched_ReplaceTheListButNotATypedModel() => Ui.RunAsync(async () =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        TypeModel(window, panel, "my-own-model");
        panel.Controller.ModelListSource = (_, _, _) =>
            Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([new("newest", null, default), new("older", null, default)]);
        TypeKey(window, panel, "a-key");

        await panel.Controller.RefreshModelsAsync();
        Ui.Settle();

        Models(panel).Should().Equal("newest", "older");
        Model(panel).Text.Should().Be("my-own-model");
        panel.SelectedModelId.Should().Be("my-own-model");
    });

    [TestMethod]
    public Task ModelsFetched_WithTheListedModelSelected_KeepIt() => Ui.RunAsync(async () =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        PickModel(window, panel, index: 1);
        var picked = panel.SelectedModelId;
        panel.Controller.ModelListSource = (_, _, _) =>
            Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([new("newest", null, default)]);
        TypeKey(window, panel, "a-key");

        await panel.Controller.RefreshModelsAsync();
        Ui.Settle();

        Model(panel).Text.Should().Be(picked);
        panel.SelectedModelId.Should().Be(picked);
    });

    [TestMethod]
    public Task ModelsNotFetched_KeepsTheBuiltInListAndSaysSo() => Ui.RunAsync(async () =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        panel.Controller.ModelListSource = (_, _, _) =>
            Task.FromException<IReadOnlyList<ScriptChatModelInfo>>(new HttpRequestException("offline"));
        TypeKey(window, panel, "a-key");

        await panel.Controller.RefreshModelsAsync();
        Ui.Settle();

        Models(panel).Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.Claude));
        Status(panel).Should().Be("Could not fetch the model list: offline");
    });

    [TestMethod]
    public Task TestConnection_DisablesTheButtonsUntilItIsAnswered() => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        using var panel = new ScriptChatSettingsPanel();
        panel.Controller.ClientFactory = (_, _) => held;
        var window = Ui.Show(panel);
        Button[] buttons = [panel.Find<Button>("_applyButton"), panel.Find<Button>("_testButton"), panel.Find<Button>("_forgetKeyButton")];
        TypeKey(window, panel, "a-key");

        window.Click(panel.Find<Button>("_testButton"));
        buttons.Should().OnlyContain(b => !b.IsEffectivelyEnabled);
        Status(panel).Should().Be("Testing…");
        held.Release(FakeChatClient.Text("ok"));
        await Ui.WaitUntilAsync(() => Status(panel) == "Connection succeeded.");

        buttons.Should().OnlyContain(b => b.IsEffectivelyEnabled);
    });

    [TestMethod]
    public Task TemporaryKeyNote_ShowsOnlyWhenNothingKeepsTheKey() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        Ui.Show(panel);
        const string note = "only kept in memory";

        panel.Shows(note).Should().BeTrue("there is no store");
        panel.KeyStore = new FakeApiKeyStore();
        Ui.Settle();
        panel.Shows(note).Should().BeFalse("the host has a store");
        panel.KeyStore = new SessionApiKeyStore();
        Ui.Settle();
        panel.Shows(note).Should().BeTrue("the store is only in memory");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task TabChange_KeepsWhatWasTyped() => Ui.RunAsync(() =>
    {
        using var panel = new ScriptChatSettingsPanel();
        var window = Ui.Show(panel);
        TypeModel(window, panel, "my-own-model");
        TypeKey(window, panel, "a-key");

        window.Content = null;
        Ui.Settle();
        window.Content = panel;
        Ui.Settle();

        Key(panel).Text.Should().Be("a-key");
        Model(panel).Text.Should().Be("my-own-model");
        panel.BuildClientOptions().ApiKey.Should().Be("a-key");
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task Dispose_DuringAConnectionTest_AbandonsIt() => Ui.RunAsync(async () =>
    {
        var held = new HeldChatClient();
        var panel = new ScriptChatSettingsPanel();
        panel.Controller.ClientFactory = (_, _) => held;
        var window = Ui.Show(panel);
        TypeKey(window, panel, "a-key");
        window.Click(panel.Find<Button>("_testButton"));

        panel.Dispose();
        held.Release(FakeChatClient.Text("ok"));
        await Ui.WaitUntilAsync(() => !panel.Controller.IsBusy);

        panel.Controller.StatusText.Should().NotContain("succeeded");
        ((Action)panel.Dispose).Should().NotThrow("disposing twice is allowed");
    });

    internal static ComboBox Provider(ScriptChatSettingsPanel panel) => panel.Find<ComboBox>("_providerComboBox");

    internal static ComboBox Model(ScriptChatSettingsPanel panel) => panel.Find<ComboBox>("_modelComboBox");

    internal static TextBox Key(ScriptChatSettingsPanel panel) => panel.Find<TextBox>("_apiKeyTextBox");

    internal static string Status(ScriptChatSettingsPanel panel) => panel.Find<TextBlock>("_statusText").Text ?? "";

    internal static void TypeKey(Window window, ScriptChatSettingsPanel panel, string key) =>
        ReplaceText(window, Key(panel), key);

    internal static void TypeModel(Window window, ScriptChatSettingsPanel panel, string model) =>
        ReplaceText(window, Model(panel).All<TextBox>().Single(), model);

    /// <summary>Opens a list and picks the item below the current one, with the keyboard.</summary>
    internal static void PickNext(Window window, ComboBox box)
    {
        box.IsDropDownOpen = true;
        Ui.Settle();
        window.Press(PhysicalKey.ArrowDown);
        window.Press(PhysicalKey.Enter);
        box.IsDropDownOpen.Should().BeFalse();
    }

    /// <summary>Opens the model list and clicks an item.</summary>
    private static void PickModel(Window window, ScriptChatSettingsPanel panel, int index)
    {
        Model(panel).IsDropDownOpen = true;
        Ui.Settle();
        window.Click(Model(panel).ContainerFromIndex(index)!);
        Model(panel).IsDropDownOpen.Should().BeFalse();
    }

    private static IEnumerable<string?> Models(ScriptChatSettingsPanel panel) => Model(panel).Items.Cast<string?>();

    private static void ReplaceText(Window window, TextBox box, string text)
    {
        box.Focus();
        box.SelectAll();
        window.KeyTextInput(text);
        Ui.Settle();
    }
}
