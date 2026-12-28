using Avalonia.Controls;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;
using CDS.ScriptChat.TestHost;

using static CDS.ScriptChat.Avalonia.Tests.SettingsPanelTests;

using TestHostWindow = CDS.ScriptChat.TestHost.MainWindow;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Covers the Avalonia test host, whose canned conversations need no key.</summary>
[TestClass]
[TestCategory("TestHost")]
public sealed class TestHostTests
{
    [TestMethod]
    public Task PatchDemo_ProposesAnEditThatCanBeAccepted() => Ui.RunAsync(async () =>
    {
        using var logs = new CapturingLoggerProvider();
        var window = Show(logs, DemoConversation.Patch);
        await Ui.WaitUntilAsync(() => window.All<DiffView>().Any());

        window.Click(window.Find<Button>("_acceptButton"));

        window.Find<TextBox>("_scriptTextBox").Text.Should().Contain("var result = frame.Rebase();");
        window.Close();
    });

    [TestMethod]
    public Task MarkdownDemo_ShowsItsReply() => Ui.RunAsync(async () =>
    {
        using var logs = new CapturingLoggerProvider();
        var window = Show(logs, DemoConversation.Markdown);

        await Ui.WaitUntilAsync(() => window.Shows("Detectors"));

        window.Shows("only kept in memory").Should().BeTrue("a demo is given no key store");
        window.Close();
    });

    /// <summary>The key is not a real one, and nothing is sent, so no provider is contacted.</summary>
    [TestMethod]
    public Task KeyApplied_TurnsTheChatOnWithTheHostsOrientation() => Ui.RunAsync(() =>
    {
        using var logs = new CapturingLoggerProvider();
        var window = Show(logs, DemoConversation.None);
        var settings = window.All<ScriptChatSettingsPanel>().Single();
        window.Shows("Enter your API key above, then choose Apply.").Should().BeTrue();

        TypeKey(window, settings, "zebra-key");
        window.Click(settings.Find<Button>("_applyButton"));

        window.All<ScriptChatPanel>().Single().IsReady.Should().BeTrue();
        HostOrientationResolver.Resolve(null, Path.Combine(AppContext.BaseDirectory, "kestrel")).Should().Contain("Kestrel");
        logs.Entries.Should().Contain(e => e.EventId.Name == "ConfigurationApplied");
        logs.Entries.Should().NotContain(e => e.ToString().Contains("zebra"));
        window.Close();
        return Task.CompletedTask;
    });

    [TestMethod]
    public Task KeyAlreadySaved_ChatIsReadyWithoutApplyingItAgain() => Ui.RunAsync(() =>
    {
        using var logs = new CapturingLoggerProvider();
        var store = new FakeApiKeyStore { [ScriptChatProvider.Claude] = "zebra-key" };
        var window = Show(logs, DemoConversation.None, store);

        window.All<ScriptChatPanel>().Single().IsReady.Should().BeTrue();
        window.Find<TextBox>("_inputTextBox").IsEffectivelyEnabled.Should().BeTrue();
        window.Close();
        return Task.CompletedTask;
    });

    private static TestHostWindow Show(CapturingLoggerProvider logs, DemoConversation demo, IApiKeyStore? keyStore = null)
    {
        var window = new TestHostWindow(logs, logFilePath: null, keyStore, demo);
        window.Show();
        Ui.Settle();
        return window;
    }
}
