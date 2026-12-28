using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("HostController")]
public sealed class ScriptChatHostControllerTests
{
    private const string ReadyStatus = "Ready · Claude · some-model";

    private static ScriptChatClientOptions Options => new()
    {
        Provider = ScriptChatProvider.Claude,
        ApiKey = "sk-ant-not-a-real-key",
        ModelId = "some-model",
    };

    [TestMethod]
    public void SetTargets_AnnouncesTheTargetsBeforeTheSelection()
    {
        using var host = CreateHost();
        var changed = new List<string?>();
        host.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        host.SetTargets(MakeTarget("A"), MakeTarget("B"));

        host.Targets.Select(target => target.DisplayName).Should().Equal("A", "B");
        host.SelectedTargetIndex.Should().Be(0);
        changed.Should().ContainInConsecutiveOrder(
            nameof(ScriptChatHostController.Targets),
            nameof(ScriptChatHostController.SelectedTargetIndex));
    }

    [TestMethod]
    public void ApplyConfiguration_WhenTheChoiceCannotBeSaved_StillConfiguresTheChat()
    {
        using var logs = new CapturingLoggerProvider();
        using var host = CreateHost();
        host.LoggerFactory = logs;
        host.SetTargets(MakeTarget("A"));
        host.UseStoredKey(new FakeApiKeyStore(), () => null, _ => throw new IOException("settings file locked"));

        host.ApplyConfiguration(Options);

        host.Chat.StatusText.Should().Be(ReadyStatus);
        var failure = logs.Entries.Single(e => e.EventId.Name == "PreferenceNotSaved");
        failure.Message.Should().Contain("ErrorType=IOException");
        failure.Exception.Should().BeNull();
    }

    [TestMethod]
    public void SetTargets_Empty_Throws()
    {
        using var host = CreateHost();

        var act = () => host.SetTargets();

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(2)]
    public void SelectedTargetIndex_IdentifyingNoTarget_IsIgnored(int index)
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"), MakeTarget("B"));
        host.SelectedTargetIndex = 1;

        host.SelectedTargetIndex = index;

        host.SelectedTargetIndex.Should().Be(1);
    }

    [TestMethod]
    public async Task SwitchingTarget_KeepsEachConversationAndItsScript()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"), MakeTarget("B"));
        host.Configure(Options);
        host.Chat.StatusText.Should().Be(ReadyStatus);

        // Fails before any network call, which is enough to put turns in one conversation.
        host.Chat.InputText = "about A";
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await host.Chat.SendAsync(cancelled.Token);
        host.Chat.InputText = string.Empty;

        host.SelectedTargetIndex = 1;
        host.Chat.Transcript.Should().BeEmpty();
        host.Chat.ScriptTextProvider!().Should().Be("// B");

        host.SelectedTargetIndex = 0;
        host.Chat.Transcript.Select(entry => entry.Turn.Text).Should().Equal("about A");
        host.Chat.ScriptTextProvider!().Should().Be("// A");
        host.Chat.StatusText.Should().Be(ReadyStatus);
    }

    [TestMethod]
    public void AddScript_AfterConfigure_KeepsTheSelectionAndGivesItAConversation()
    {
        using var host = CreateHost();
        host.Configure(Options);
        host.AddScript("A", () => "// A", _ => { }, () => new ScriptChatSessionOptions());

        host.AddScript("B", () => "// B", _ => { }, () => new ScriptChatSessionOptions());

        host.SelectedTargetIndex.Should().Be(0);
        host.SelectedTargetIndex = 1;
        host.Chat.IsReady.Should().BeTrue();
        host.CanStartNewConversation.Should().BeTrue();
    }

    [TestMethod]
    public void StartNewConversation_RebuildsTheSelectedSessionOnly()
    {
        var built = new List<string>();
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A", built), MakeTarget("B", built));
        host.Configure(Options);
        built.Clear();

        host.StartNewConversation();

        built.Should().Equal("A");
    }

    [TestMethod]
    public void SetUnavailable_IsShownForEveryTarget()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"), MakeTarget("B"));
        host.Configure(Options);

        host.SetUnavailable("Switched off.");
        host.SelectedTargetIndex = 1;

        host.Chat.StatusText.Should().Be("Switched off.");
        host.Chat.IsReady.Should().BeFalse();
        host.CanStartNewConversation.Should().BeFalse();
    }

    [TestMethod]
    public void Configure_UnusableOptions_SwitchesOffWithTheReason()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));

        host.Configure(Options with { Provider = ScriptChatProvider.Grok });

        host.Chat.StatusText.Should().StartWith("That configuration could not be used: ");
    }

    [TestMethod]
    public void UseStoredKey_WithAStoredKey_ConfiguresTheRememberedProviderAndModel()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));

        host.UseStoredKey(
            new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "a-key" },
            () => new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "some-model"),
            _ => { });

        host.Chat.StatusText.Should().Be("Ready · OpenAI · some-model");
    }

    [TestMethod]
    public void UseStoredKey_WithNoKey_PointsAtTheSettings()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));

        host.UseStoredKey(new FakeApiKeyStore(), () => null, _ => { });

        host.Chat.StatusText.Should().StartWith("No API key yet.");
    }

    [TestMethod]
    public void UseStoredKey_KeyCannotBeRead_SaysSo()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));

        host.UseStoredKey(new FakeApiKeyStore { LoadThrows = new IOException("locked") }, () => null, _ => { });

        host.Chat.StatusText.Should().StartWith("The stored API key could not be read.");
    }

    [TestMethod]
    public void UseStoredKey_StoreThrowsAnythingElse_SaysSoAndLogsOnlyItsTypeAndCode()
    {
        using var logs = new CapturingLoggerProvider();
        using var host = CreateHost();
        host.LoggerFactory = logs;
        host.SetTargets(MakeTarget("A"));
        var store = new FakeApiKeyStore { LoadThrows = new NotSupportedException("sk-zebra") };

        host.UseStoredKey(store, () => null, _ => { });

        host.Chat.StatusText.Should().StartWith("The stored API key could not be read.");
        host.ApiKeyStore.Should().BeSameAs(store);
        host.CurrentPreference.Should().NotBeNull("the settings open on it");
        logs.Entries.Single(e => e.EventId.Name == "ApiKeyStoreFailed").Message.Should().Contain("ErrorType=NotSupportedException");
        logs.Entries.Should().NotContain(e => e.ToString().Contains("zebra"));
    }

    [TestMethod]
    public void UseStoredKey_TheChoiceCannotBeLoaded_StartsOnClaude()
    {
        using var logs = new CapturingLoggerProvider();
        using var host = CreateHost();
        host.LoggerFactory = logs;
        host.SetTargets(MakeTarget("A"));

        host.UseStoredKey(
            new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" },
            () => throw new InvalidOperationException("zebra"),
            _ => { });

        host.Chat.StatusText.Should().StartWith("Ready · Claude · ");
        logs.Entries.Single(e => e.EventId.Name == "PreferenceNotLoaded").Message.Should().Contain("ErrorType=InvalidOperationException");
        logs.Entries.Should().NotContain(e => e.ToString().Contains("zebra"));
    }

    [TestMethod]
    public void UseStoredKey_RememberedProviderIsNotKnown_StartsOnClaude()
    {
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));

        host.UseStoredKey(
            new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" },
            () => new ScriptChatProviderPreference((ScriptChatProvider)99, null),
            _ => { });

        host.Chat.StatusText.Should().StartWith("Ready · Claude · ");
    }

    [TestMethod]
    public void ApplyConfiguration_RemembersTheProviderAndModelThenConfigures()
    {
        ScriptChatProviderPreference? saved = null;
        using var host = CreateHost();
        host.SetTargets(MakeTarget("A"));
        host.UseStoredKey(new FakeApiKeyStore(), () => null, preference => saved = preference);

        host.ApplyConfiguration(Options);

        saved.Should().Be(new ScriptChatProviderPreference(ScriptChatProvider.Claude, "some-model"));
        host.Chat.StatusText.Should().Be(ReadyStatus);
    }

    [TestMethod]
    public void CurrentPreference_RememberedButNoKey_IsStillTheRememberedOne()
    {
        var remembered = new ScriptChatProviderPreference(ScriptChatProvider.OpenAI, "some-model");
        using var host = CreateHost();

        host.UseStoredKey(new FakeApiKeyStore(), () => remembered, _ => { });

        host.CurrentPreference.Should().Be(remembered);
    }

    [TestMethod]
    public void CurrentPreference_FollowsWhatIsConfigured()
    {
        using var host = CreateHost();
        host.CurrentPreference.Should().BeNull();

        host.Configure(Options);

        host.CurrentPreference.Should().Be(new ScriptChatProviderPreference(ScriptChatProvider.Claude, "some-model"));
    }

    private static ScriptChatHostController CreateHost() => new(new ScriptChatController());

    private static ScriptChatTarget MakeTarget(string name, List<string>? built = null) => new()
    {
        DisplayName = name,
        ScriptTextProvider = () => $"// {name}",
        ScriptTextSetter = _ => { },
        CreateSessionOptions = () =>
        {
            built?.Add(name);
            return new ScriptChatSessionOptions();
        },
    };
}
