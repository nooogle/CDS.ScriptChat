using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.WinForms;

namespace CDS.ScriptChat.WinForms.Tests;

[TestClass]
[TestCategory("Settings")]
public sealed class ScriptChatSettingsPanelTests
{
    [TestMethod]
    public void Constructed_Always_DefaultsToClaudeAndItsDefaultModel()
    {
        using var panel = new ScriptChatSettingsPanel();

        panel.SelectedProvider.Should().Be(ScriptChatProvider.Claude);
        panel.SelectedModelId.Should().Be(ScriptChatModels.ClaudeDefault);
    }

    [TestMethod]
    public void Constructed_Always_HasNoApiKey()
    {
        using var panel = new ScriptChatSettingsPanel();

        panel.HasApiKey.Should().BeFalse();
    }

    [TestMethod]
    public void BuildClientOptions_NoApiKeyEntered_Throws()
    {
        using var panel = new ScriptChatSettingsPanel();

        var act = () => panel.BuildClientOptions();

        act.Should().Throw<InvalidOperationException>().WithMessage("*API key*");
    }

    [TestMethod]
    public void KeyStore_SetWithAStoredKey_LoadsItForTheSelectedProvider()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "sk-ant-stored");
        using var panel = new ScriptChatSettingsPanel();

        panel.KeyStore = store;

        panel.HasApiKey.Should().BeTrue();
        panel.BuildClientOptions().ApiKey.Should().Be("sk-ant-stored");
    }

    [TestMethod]
    public void KeyStore_SetWithNothingStored_LeavesTheKeyBlank()
    {
        using var panel = new ScriptChatSettingsPanel();

        panel.KeyStore = new InMemoryApiKeyStore();

        panel.HasApiKey.Should().BeFalse();
    }

    [TestMethod]
    public void Apply_WithAStoredKeyLoaded_RaisesConfigurationAppliedWithTheSelection()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "sk-ant-stored");
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };
        ScriptChatConfigurationEventArgs? applied = null;
        panel.ConfigurationApplied += (_, e) => applied = e;

        ClickButton(panel, "_applyButton");

        applied.Should().NotBeNull();
        applied!.ClientOptions.Provider.Should().Be(ScriptChatProvider.Claude);
        applied.ClientOptions.ModelId.Should().Be(ScriptChatModels.ClaudeDefault);
    }

    [TestMethod]
    public void Dispose_WithAKeyShown_ClearsItButLeavesItStored()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "sk-ant-stored");
        var panel = new ScriptChatSettingsPanel { KeyStore = store };
        var box = (TextBox)panel.Controls.Find("_apiKeyTextBox", searchAllChildren: true).Single();
        box.Text.Should().Be("sk-ant-stored");

        panel.Dispose();

        box.Text.Should().BeEmpty();
        panel.HasApiKey.Should().BeFalse();
        store.Load(ScriptChatProvider.Claude).Should().Be("sk-ant-stored");
    }

    [TestMethod]
    public void Apply_WithNoApiKey_RaisesNothing()
    {
        using var panel = new ScriptChatSettingsPanel();
        var raised = false;
        panel.ConfigurationApplied += (_, _) => raised = true;

        ClickButton(panel, "_applyButton");

        raised.Should().BeFalse();
    }

    [TestMethod]
    public void Apply_WithAKeyEntered_PersistsItToTheStore()
    {
        var store = new InMemoryApiKeyStore();
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };
        SetApiKey(panel, "sk-ant-typed-in");

        ClickButton(panel, "_applyButton");

        store.Load(ScriptChatProvider.Claude).Should().Be("sk-ant-typed-in");
    }

    [TestMethod]
    public void ForgetKey_AfterStoringOne_ClearsBothTheBoxAndTheStore()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "sk-ant-stored");
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };

        ClickButton(panel, "_forgetKeyButton");

        panel.HasApiKey.Should().BeFalse();
        store.Load(ScriptChatProvider.Claude).Should().BeNull();
    }

    [TestMethod]
    public void SelectedProvider_ChangedToOpenAI_SwapsTheModelListAndTheLoadedKey()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "claude-key");
        store.Save(ScriptChatProvider.OpenAI, "openai-key");
        using var panel = new ScriptChatSettingsPanel { KeyStore = store };

        SelectProvider(panel, ScriptChatProvider.OpenAI);

        panel.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        panel.SelectedModelId.Should().Be(ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI));
        panel.BuildClientOptions().ApiKey.Should().Be("openai-key");
    }

    [TestMethod]
    public async Task RefreshModels_ProviderReturnsAList_ShowsItInOrderAndKeepsTheEnteredModel()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "claude-key");
        using var panel = CreatePanel(
            (_, _, _) => Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>(
            [
                new("claude-newest", null, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)),
                new("claude-older", null, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            ]),
            store);

        await panel.Controller.RefreshModelsAsync();

        ModelItems(panel).Should().Equal("claude-newest", "claude-older");
        panel.SelectedModelId.Should().Be(ScriptChatModels.ClaudeDefault);
    }

    [TestMethod]
    public async Task RefreshModels_FetchFails_KeepsTheBuiltInListAndSaysSo()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Claude, "claude-key");
        using var panel = CreatePanel(
            (_, _, _) => Task.FromException<IReadOnlyList<ScriptChatModelInfo>>(
                new HttpRequestException("401 Unauthorized")),
            store);

        await panel.Controller.RefreshModelsAsync();

        ModelItems(panel).Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.Claude));
        StatusText(panel).Should().Contain("Could not fetch the model list");
    }

    [TestMethod]
    public async Task RefreshModels_NoKey_NeverAsksTheProvider()
    {
        var asked = false;
        using var panel = CreatePanel(
            (_, _, _) =>
            {
                asked = true;
                return Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]);
            });

        await panel.Controller.RefreshModelsAsync();

        asked.Should().BeFalse();
    }

    [TestMethod]
    public async Task RefreshModels_Grok_NeverAsksTheProvider()
    {
        var store = new InMemoryApiKeyStore();
        store.Save(ScriptChatProvider.Grok, "grok-key");
        var asked = false;
        using var panel = CreatePanel(
            (_, _, _) =>
            {
                asked = true;
                return Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]);
            },
            store);
        SelectProvider(panel, ScriptChatProvider.Grok);

        await panel.Controller.RefreshModelsAsync();

        asked.Should().BeFalse();
    }

    [TestMethod]
    public void SelectedProvider_ChangedWithNoKeyStore_ClearsTheKeyAndNeverSendsItToTheNewProvider()
    {
        var askedWith = new List<ScriptChatProvider>();
        using var panel = CreatePanel(
            (provider, _, _) =>
            {
                askedWith.Add(provider);
                return Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]);
            });
        SetApiKey(panel, "sk-ant-typed-in");

        SelectProvider(panel, ScriptChatProvider.OpenAI);

        panel.HasApiKey.Should().BeFalse();
        askedWith.Should().NotContain(ScriptChatProvider.OpenAI);
    }

    [TestMethod]
    public void ModelPickedFromTheList_IsTheOneApplied()
    {
        // Driven by a real key message, because setting SelectedIndex takes a different route
        // through the control than a user does.
        using var form = new Form { ShowInTaskbar = false, Opacity = 0 };
        var panel = new ScriptChatSettingsPanel { Dock = DockStyle.Fill };
        form.Controls.Add(panel);
        form.Show();
        var combo = panel.Controls.Find("_modelComboBox", searchAllChildren: true).OfType<ComboBox>().Single();
        const int WM_KEYDOWN = 0x0100;

        SendMessage(GetWindow(combo.Handle, 5), WM_KEYDOWN, (nint)Keys.Down, 0);

        combo.SelectedIndex.Should().BeGreaterThan(0, "the Down key should have moved the selection");
        panel.SelectedModelId.Should().Be((string)combo.Items[combo.SelectedIndex]!);
    }

    [TestMethod]
    public void ModelTypedIn_SurvivesTheListBeingRefreshed()
    {
        using var panel = new ScriptChatSettingsPanel();
        var combo = panel.Controls.Find("_modelComboBox", searchAllChildren: true).OfType<ComboBox>().Single();
        combo.CreateControl();
        combo.Text = "my-own-model";

        panel.Controller.ModelListSource = (_, _, _) =>
            Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([new("claude-newest", null, default)]);
        SetApiKey(panel, "a-key");
        panel.Controller.RefreshModelsAsync().GetAwaiter().GetResult();

        ModelItems(panel).Should().Equal("claude-newest");
        combo.Text.Should().Be("my-own-model");
        panel.SelectedModelId.Should().Be("my-own-model");
    }

    [TestMethod]
    public async Task ModelTypedInAnotherCase_IsAppliedAsTheBoxShowsIt()
    {
        using var form = new Form { ShowInTaskbar = false, Opacity = 0 };
        var panel = new ScriptChatSettingsPanel { Dock = DockStyle.Fill };
        form.Controls.Add(panel);
        form.Show();
        var combo = panel.Controls.Find("_modelComboBox", searchAllChildren: true).OfType<ComboBox>().Single();
        combo.Text = "CLAUDE-NEWEST";
        panel.Controller.ModelListSource = (_, _, _) =>
            Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([new("claude-newest", null, default)]);
        SetApiKey(panel, "a-key");

        await panel.Controller.RefreshModelsAsync();

        // The combo box adopts the casing of a matching item by itself.
        combo.Text.Should().Be("claude-newest");
        panel.BuildClientOptions().ModelId.Should().Be("claude-newest");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint command);

    private static ScriptChatSettingsPanel CreatePanel(
        Func<ScriptChatProvider, string, CancellationToken, Task<IReadOnlyList<ScriptChatModelInfo>>> modelListSource,
        IApiKeyStore? store = null)
    {
        var panel = new ScriptChatSettingsPanel();
        panel.Controller.ModelListSource = modelListSource;
        panel.KeyStore = store;
        return panel;
    }

    private static IEnumerable<string> ModelItems(ScriptChatSettingsPanel panel) =>
        panel.Controls.Find("_modelComboBox", searchAllChildren: true)
            .OfType<ComboBox>().Single().Items.Cast<string>();

    private static string StatusText(ScriptChatSettingsPanel panel) =>
        panel.Controls.Find("_statusLabel", searchAllChildren: true).Single().Text;

    private static void ClickButton(ScriptChatSettingsPanel panel, string name) =>
        panel.Controls.Find(name, searchAllChildren: true).OfType<Button>().Single().PerformClick();

    private static void SetApiKey(ScriptChatSettingsPanel panel, string key) =>
        panel.Controls.Find("_apiKeyTextBox", searchAllChildren: true).OfType<TextBox>().Single().Text = key;

    private static void SelectProvider(ScriptChatSettingsPanel panel, ScriptChatProvider provider) =>
        panel.Controls.Find("_providerComboBox", searchAllChildren: true)
            .OfType<ComboBox>().Single().SelectedItem = provider;

    /// <summary>A key store that keeps everything in memory, so tests never touch DPAPI or disk.</summary>
    private sealed class InMemoryApiKeyStore : IApiKeyStore
    {
        private readonly Dictionary<ScriptChatProvider, string> _keys = [];

        public string? Load(ScriptChatProvider provider) =>
            _keys.TryGetValue(provider, out var key) ? key : null;

        public void Save(ScriptChatProvider provider, string apiKey) => _keys[provider] = apiKey;

        public void Clear(ScriptChatProvider provider) => _keys.Remove(provider);
    }
}
