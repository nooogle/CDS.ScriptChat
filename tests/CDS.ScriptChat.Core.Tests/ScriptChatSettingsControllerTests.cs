using System.Net;
using System.Reflection;

using AwesomeAssertions;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("SettingsController")]
public sealed class ScriptChatSettingsControllerTests
{
    [TestMethod]
    public void NewController_StartsOnClaudeWithItsDefaultModelAndNoKey()
    {
        var controller = CreateController();

        controller.SelectedProvider.Should().Be(ScriptChatProvider.Claude);
        controller.ModelId.Should().Be(ScriptChatModels.ClaudeDefault);
        controller.ModelIds.Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.Claude));
        controller.HasApiKey.Should().BeFalse();
    }

    [TestMethod]
    public void SelectedProvider_Changed_LoadsThatProvidersModelsAndKey()
    {
        var controller = CreateController(new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "openai-key" });

        controller.SelectedProvider = ScriptChatProvider.OpenAI;

        controller.ApiKey.Should().Be("openai-key");
        controller.ModelIds.Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.OpenAI));
        controller.ModelId.Should().Be(ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI));
    }

    [TestMethod]
    public void SelectedProvider_ChangedWithNoKeyStore_NeverSendsTheKeyToTheNewProvider()
    {
        var asked = new List<ScriptChatProvider>();
        var controller = CreateController();
        controller.ModelListSource = (provider, _, _) =>
        {
            asked.Add(provider);
            return Models();
        };
        controller.ApiKey = "sk-ant-typed-in";

        controller.SelectedProvider = ScriptChatProvider.OpenAI;

        controller.HasApiKey.Should().BeFalse();
        asked.Should().BeEmpty();
    }

    [TestMethod]
    public void Apply_Complete_StoresTheTrimmedKeyAndRaisesTheEvent()
    {
        var store = new FakeApiKeyStore();
        var controller = CreateController(store);
        ScriptChatClientOptions? applied = null;
        controller.ConfigurationApplied += (_, e) => applied = e.ClientOptions;
        controller.ApiKey = "  a-key  ";
        controller.ModelId = " some-model ";

        controller.Apply();

        applied!.ApiKey.Should().Be("a-key");
        applied.ModelId.Should().Be("some-model");
        store.Load(ScriptChatProvider.Claude).Should().Be("a-key");
        controller.StatusText.Should().Be("Applied Claude · some-model.");
    }

    [TestMethod]
    [DataRow("", "some-model", "No API key has been entered.")]
    [DataRow("a-key", " ", "No model has been selected.")]
    public void Apply_Incomplete_SaysWhatIsMissing(string apiKey, string modelId, string expected)
    {
        var controller = CreateController();
        var raised = false;
        controller.ConfigurationApplied += (_, _) => raised = true;
        controller.ApiKey = apiKey;
        controller.ModelId = modelId;

        controller.Apply();

        raised.Should().BeFalse();
        controller.StatusText.Should().Be(expected);
    }

    [TestMethod]
    public void Apply_KeyCannotBeStored_SaysSoAndDoesNotApply()
    {
        var controller = CreateController(new FakeApiKeyStore { SaveThrows = new IOException("disk full") });
        var raised = false;
        controller.ConfigurationApplied += (_, _) => raised = true;
        controller.ApiKey = "a-key";

        controller.Apply();

        raised.Should().BeFalse();
        controller.StatusText.Should().Be("Could not store the key, so it was not applied. The key store failed. A key stored earlier may have been removed.");
    }

    [TestMethod]
    public void DiscardChanges_NothingAppliedYet_PutsBackTheStartingValues()
    {
        var controller = CreateController(new FakeApiKeyStore { [ScriptChatProvider.Claude] = "stored" });
        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        controller.ModelId = "typed-model";
        controller.ApiKey = "typed-key";

        controller.DiscardChanges();

        controller.SelectedProvider.Should().Be(ScriptChatProvider.Claude);
        controller.ModelIds.Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.Claude));
        controller.ModelId.Should().Be(ScriptChatModels.ClaudeDefault);
        controller.ApiKey.Should().Be("stored");
        controller.StatusText.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DiscardChanges_AfterApply_PutsBackWhatWasApplied(bool withStore)
    {
        var controller = CreateController(withStore ? new FakeApiKeyStore() : null);
        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        controller.ModelId = "applied-model";
        controller.ApiKey = "applied-key";
        controller.Apply();
        controller.SelectedProvider = ScriptChatProvider.Claude;
        controller.ModelId = "typed-model";
        controller.ApiKey = "typed-key";

        controller.DiscardChanges();

        controller.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        controller.ModelId.Should().Be("applied-model");
        controller.ApiKey.Should().Be("applied-key");
    }

    [TestMethod]
    public void ShowApplied_BeforeTheKeyStore_ShowsThatProviderAndReadsOnlyItsKey()
    {
        var store = new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "stored" };
        var controller = CreateController();

        controller.ShowApplied(new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "remembered-model"));
        controller.KeyStore = store;

        controller.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        controller.ModelId.Should().Be("remembered-model");
        controller.ApiKey.Should().Be("stored");
        store.Loaded.Should().Equal(ScriptChatProvider.OpenAI);
    }

    [TestMethod]
    public void ShowApplied_ThenEditedAndDiscarded_ReturnsToIt()
    {
        var controller = CreateController();
        controller.ShowApplied(new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "remembered-model"));
        controller.SelectedProvider = ScriptChatProvider.Claude;

        controller.DiscardChanges();

        controller.SelectedProvider.Should().Be(ScriptChatProvider.OpenAI);
        controller.ModelId.Should().Be("remembered-model");
    }

    [TestMethod]
    public void ShowApplied_NoModelRemembered_ShowsTheProvidersDefault()
    {
        var controller = CreateController();

        controller.ShowApplied(new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, null));

        controller.ModelId.Should().Be(ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI));
    }

    [TestMethod]
    public void ShowApplied_AnotherProviderWithNoStore_DoesNotCarryTheKeyAcross()
    {
        var controller = CreateController();
        controller.ApiKey = "claude-key";
        controller.Apply();

        controller.ShowApplied(new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, null));

        controller.HasApiKey.Should().BeFalse();
    }

    [TestMethod]
    public void ShowApplied_UnknownProvider_ShowsClaudeSoTheUserCanRecover()
    {
        var controller = CreateController();

        controller.ShowApplied(new ScriptChatProviderPreference((ScriptChatProvider)99, "some-model"));

        controller.SelectedProvider.Should().Be(ScriptChatProvider.Claude);
        controller.ModelId.Should().Be(ScriptChatModels.ClaudeDefault);
    }

    [TestMethod]
    public void DiscardChanges_AfterForgettingAnotherProvidersKey_KeepsTheAppliedOne()
    {
        var controller = CreateController();
        controller.ApiKey = "claude-key";
        controller.Apply();
        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        controller.ApiKey = "openai-key";
        controller.ForgetKey();

        controller.DiscardChanges();

        controller.ApiKey.Should().Be("claude-key");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DiscardChanges_AfterTheKeyWasForgotten_DoesNotBringItBack(bool withStore)
    {
        var controller = CreateController(withStore ? new FakeApiKeyStore() : null);
        controller.ApiKey = "applied-key";
        controller.Apply();
        controller.ForgetKey();

        controller.DiscardChanges();

        controller.HasApiKey.Should().BeFalse();
    }

    [TestMethod]
    public async Task DiscardChanges_DuringAConnectionTest_AbandonsItWithoutReportingAResult()
    {
        var client = new HeldChatClient();
        var controller = CreateController();
        controller.ClientFactory = (_, _) => client;
        controller.ApiKey = "typed-key";
        var test = controller.TestConnectionAsync();

        controller.DiscardChanges();
        client.Release(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        await test;

        controller.StatusText.Should().BeEmpty();
        controller.IsBusy.Should().BeFalse();
    }

    [TestMethod]
    public void KeyStore_ReadFails_SaysSoAndLeavesTheKeyBlank()
    {
        var controller = CreateController(new FakeApiKeyStore { LoadThrows = new IOException("locked") });

        controller.HasApiKey.Should().BeFalse();
        controller.StatusText.Should().Be("Could not read the stored key. Enter it again.");
    }

    [TestMethod]
    public void ForgetKey_RemovesItFromTheStore()
    {
        var store = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" };
        var controller = CreateController(store);

        controller.ForgetKey();

        controller.HasApiKey.Should().BeFalse();
        store.Load(ScriptChatProvider.Claude).Should().BeNull();
        controller.StatusText.Should().Be("Key removed. A chat already using it keeps it until you apply another key or close the app.");
    }

    [TestMethod]
    public async Task TestConnection_IsBusyUntilTheReplyThenReportsSuccess()
    {
        var held = new HeldChatClient();
        var controller = CreateController();
        controller.ClientFactory = (_, _) => held;
        controller.ApiKey = "a-key";

        var test = controller.TestConnectionAsync();
        controller.IsBusy.Should().BeTrue();
        controller.StatusText.Should().Be("Testing…");
        held.Release(FakeChatClient.Text("ok"));
        await test;

        controller.IsBusy.Should().BeFalse();
        controller.StatusText.Should().Be("Connection succeeded.");
    }

    [TestMethod]
    public async Task TestConnection_Fails_ReportsWhyAndIsNoLongerBusy()
    {
        var controller = CreateController();
        controller.ClientFactory = (_, _) => throw new NotSupportedException("not wired");
        controller.ApiKey = "a-key";

        await controller.TestConnectionAsync();

        controller.IsBusy.Should().BeFalse();
        controller.StatusText.Should().Be("Connection failed: not wired");
    }

    [TestMethod]
    [DataRow(ScriptChatProvider.Claude)]
    [DataRow(ScriptChatProvider.OpenAI)]
    public async Task KeyRejectedByAProviderThatQuotesIt_IsNeitherShownNorLogged(ScriptChatProvider provider)
    {
        using var logs = new CapturingLoggerProvider(LogLevel.Trace);
        var controller = CreateController();
        controller.LoggerFactory = logs;
        controller.SelectedProvider = provider;
        controller.ClientFactory = (_, _) => QuotingProvider.CreateClient(provider);
        controller.ModelListSource = (_, key, cancellation) =>
            ScriptChatModelCatalog.ListModelsAsync(provider, key, new QuotingProvider(), cancellation);
        controller.ApiKey = "sk-very-secret";

        await controller.TestConnectionAsync();
        controller.StatusText.Should().Be("Connection failed: The provider rejected the API key.");
        await controller.RefreshModelsAsync();
        controller.StatusText.Should().Be("Could not fetch the model list: The provider rejected the API key.");

        logs.Entries.Should().Contain(e => e.EventId.Name == "ConnectionTestFailed" && e.Message.Contains("StatusCode=401"));
        logs.Entries.Should().Contain(e => e.EventId.Name == "ModelListFetchFailed" && e.Message.Contains("StatusCode=401"));
        logs.Entries.Should().NotContain(e => e.ToString().Contains(QuotingProvider.Quoted));
    }

    [TestMethod]
    [DataRow(ScriptChatProvider.Claude)]
    [DataRow(ScriptChatProvider.OpenAI)]
    public async Task TurnFailedByAProviderThatQuotesTheKey_IsNeitherShownNorLogged(ScriptChatProvider provider)
    {
        using var logs = new CapturingLoggerProvider(LogLevel.Trace);
        using var controller = new ScriptChatController { LoggerFactory = logs, ScriptTextProvider = () => "var x = 1;" };
        controller.AttachSession(new ScriptChatSession(
            QuotingProvider.CreateClient(provider),
            new ScriptChatSessionOptions { LoggerFactory = logs }));
        controller.InputText = "hello";

        await controller.SendAsync();

        var failure = controller.Transcript[^1].Turn.Text;
        failure.Should().Be("That turn failed: The provider rejected the API key.");
        logs.Entries.Should().Contain(e => e.EventId.Name == "TurnFailed" && e.Message.Contains("StatusCode=401"));
        logs.Entries.Should().Contain(e => e.EventId.Name == "SendFailed" && e.Message.Contains("StatusCode=401"));
        logs.Entries.Should().NotContain(e => e.ToString().Contains(QuotingProvider.Quoted));
    }

    [TestMethod]
    public void KeyStoreThatQuotesTheKeyWhenItFails_IsNeitherShownNorLogged()
    {
        using var logs = new CapturingLoggerProvider(LogLevel.Trace);
        var controller = CreateController();
        controller.LoggerFactory = logs;
        controller.KeyStore = new QuotingKeyStore();
        controller.StatusText.Should().Be("Could not read the stored key. Enter it again.");
        controller.ApiKey = QuotingKeyStore.Key;

        controller.Apply();
        controller.StatusText.Should().Be("Could not store the key, so it was not applied. The key store failed. A key stored earlier may have been removed.");
        controller.ForgetKey();
        controller.StatusText.Should().Be("Could not remove the stored key. The key store failed.");

        logs.Entries.Where(e => e.EventId.Name == "ApiKeyStoreFailed").Should().HaveCount(3);
        logs.Entries.Should().NotContain(e => e.ToString().Contains(QuotingKeyStore.Key));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest, "Incorrect API key provided: sk-ve***cret", false)]
    [DataRow(HttpStatusCode.Forbidden, "invalid x-api-key sk-ve***cret", false)]
    [DataRow(HttpStatusCode.BadRequest, "Your credit balance is too low", true)]
    public async Task ProviderMessage_IsShownUnlessItIsAboutTheKey(HttpStatusCode status, string message, bool shown)
    {
        var controller = CreateController();
        controller.ClientFactory = (_, _) => throw new HttpRequestException(message, null, status);
        controller.ApiKey = "sk-very-secret";

        await controller.TestConnectionAsync();

        controller.StatusText.Should().Be(
            "Connection failed: " + (shown ? message : "The provider rejected the API key."));
    }

    [TestMethod]
    public async Task RefreshModels_Fetched_ReplacesTheListAndKeepsTheEnteredModel()
    {
        var controller = CreateController();
        controller.ModelListSource = (_, _, _) => Models("newest", "older");
        controller.ApiKey = "a-key";
        controller.ModelId = "my-own-model";

        await controller.RefreshModelsAsync();

        controller.ModelIds.Should().Equal("newest", "older");
        controller.ModelId.Should().Be("my-own-model");
    }

    [TestMethod]
    public async Task RefreshModels_ProviderChangedMeanwhile_DoesNotShowTheOldProvidersList()
    {
        var claudeModels = new TaskCompletionSource<IReadOnlyList<ScriptChatModelInfo>>();
        var controller = CreateController();
        controller.ModelListSource = (_, _, _) => claudeModels.Task;
        controller.ApiKey = "a-key";
        var refresh = controller.RefreshModelsAsync();

        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        claudeModels.SetResult([new("claude-newest", null, default)]);
        await refresh;

        controller.ModelIds.Should().Equal(ScriptChatModels.ForProvider(ScriptChatProvider.OpenAI));
        controller.SelectedProvider = ScriptChatProvider.Claude;
        controller.ModelIds.Should().Equal("claude-newest");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Dispose_ClearsTheKeyForGoodAndAbandonsWhatIsRunning(bool withStore)
    {
        var store = new FakeApiKeyStore();
        var asked = new List<CancellationToken>();
        var client = new HeldChatClient();
        var controller = new ScriptChatSettingsController
        {
            ModelListSource = (_, _, cancellation) =>
            {
                asked.Add(cancellation);
                return new TaskCompletionSource<IReadOnlyList<ScriptChatModelInfo>>().Task;
            },
            ClientFactory = (_, _) => client,
            KeyStore = withStore ? store : null,
        };
        controller.ApiKey = "a-key";
        controller.Apply();
        var test = controller.TestConnectionAsync();
        store.Loaded.Clear();

        controller.Dispose();
        controller.Dispose();

        controller.HasApiKey.Should().BeFalse();
        typeof(ScriptChatSettingsController)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Select(field => field.GetValue(controller))
            .Should().NotContain("a-key", "a key applied with no store is held separately");
        asked.Should().ContainSingle().Which.IsCancellationRequested.Should().BeTrue();
        client.Release(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        await test;
        controller.StatusText.Should().BeEmpty();

        controller.ApiKey = "a-key";
        controller.HasApiKey.Should().BeFalse("a view still connected must not put the key back");
        controller.DiscardChanges();
        controller.HasApiKey.Should().BeFalse();
        controller.KeyStore = store;
        controller.HasApiKey.Should().BeFalse();
        store.Loaded.Should().BeEmpty();
        store.Load(ScriptChatProvider.Claude).Should().Be(withStore ? "a-key" : null, "disposing is not forgetting");
    }

    [TestMethod]
    public async Task Logging_NeverContainsTheKey()
    {
        using var logs = new CapturingLoggerProvider(LogLevel.Trace);
        var controller = CreateController();
        controller.LoggerFactory = logs;
        controller.KeyStore = new FakeApiKeyStore();
        controller.ClientFactory = (_, _) => new FakeChatClient(FakeChatClient.Text("ok"));
        controller.ApiKey = "sk-very-secret";

        await controller.TestConnectionAsync();
        controller.Apply();
        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        controller.ForgetKey();

        logs.Entries.Should().NotBeEmpty();
        logs.Entries.Should().NotContain(entry => entry.ToString().Contains("sk-very-secret"));
        controller.StatusText.Should().NotContain("sk-very-secret");
    }

    /// <summary>A host's store that puts the key in its errors, as one running a command might.</summary>
    private sealed class QuotingKeyStore : IApiKeyStore
    {
        public const string Key = "sk-very-secret";

        public string? Load(ScriptChatProvider provider) => throw new IOException($"load {Key}");

        public void Save(ScriptChatProvider provider, string apiKey) => throw new IOException($"save {Key}");

        public void Clear(ScriptChatProvider provider) => throw new IOException($"clear {Key}");
    }

    private static ScriptChatSettingsController CreateController(IApiKeyStore? store = null) =>
        new() { ModelListSource = (_, _, _) => Models(), KeyStore = store };

    private static Task<IReadOnlyList<ScriptChatModelInfo>> Models(params string[] ids) =>
        Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>(
            [.. ids.Select(id => new ScriptChatModelInfo(id, null, default))]);
}
