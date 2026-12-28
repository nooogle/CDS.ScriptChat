using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;
using CDS.ScriptChat.TestHost;

using Microsoft.Extensions.Logging.Abstractions;

using TestHostForm = CDS.ScriptChat.TestHost.MainForm;

namespace CDS.ScriptChat.WinForms.Tests;

/// <summary>Covers how the WinForms test host starts. The keys are not real, and nothing is sent.</summary>
[TestClass]
[TestCategory("TestHost")]
public sealed class TestHostTests
{
    private readonly string _choicePath = Path.Combine(Path.GetTempPath(), $"scriptchat-{Guid.NewGuid():N}", "provider.txt");

    [TestCleanup]
    public void RemoveChoice()
    {
        if (Directory.Exists(Path.GetDirectoryName(_choicePath)))
        {
            Directory.Delete(Path.GetDirectoryName(_choicePath)!, recursive: true);
        }
    }

    [TestMethod]
    public void KeyAlreadySaved_ChatIsReadyWithoutApplyingItAgain()
    {
        using var form = Create(new FakeApiKeyStore { [ScriptChatProvider.Claude] = "a-key" });

        Find<ScriptChatPanel>(form, "_chatPanel").IsReady.Should().BeTrue();
    }

    [TestMethod]
    public void NoKeySaved_ChatWaitsForOne()
    {
        using var form = Create(new FakeApiKeyStore());

        Find<ScriptChatPanel>(form, "_chatPanel").IsReady.Should().BeFalse();
        Find<Label>(form, "_statusLabel", "_chatPanel").Text.Should().StartWith("Enter your API key above");
    }

    [TestMethod]
    public void ProviderApplied_IsRememberedNextTime()
    {
        var store = new FakeApiKeyStore { [ScriptChatProvider.OpenAI] = "a-key" };
        using (var first = Create(store))
        {
            Find<ComboBox>(first, "_providerComboBox").SelectedItem = ScriptChatProvider.OpenAI;
            Find<ComboBox>(first, "_modelComboBox").Text = "my-model";
            Find<Button>(first, "_applyButton").PerformClick();
        }

        using var second = Create(store);

        Find<Label>(second, "_statusLabel", "_chatPanel").Text.Should().Be("Ready · OpenAI · my-model");
    }

    private TestHostForm Create(IApiKeyStore keyStore)
    {
        var form = new TestHostForm(NullLoggerFactory.Instance, logFilePath: null, keyStore, new ProviderChoiceFile(_choicePath));

        // PerformClick does nothing on a control that has never been shown.
        form.CreateControl();
        form.Show();
        return form;
    }

    // Both inner panels have a _statusLabel.
    private static T Find<T>(Control root, string name, string? within = null)
        where T : Control =>
        (within is null ? root : Find<Control>(root, within))
            .Controls.Find(name, searchAllChildren: true).OfType<T>().Single();
}
