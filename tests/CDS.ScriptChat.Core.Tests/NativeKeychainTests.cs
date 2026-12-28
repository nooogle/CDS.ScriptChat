using System.Diagnostics;
using System.Runtime.Versioning;

using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Uses the real login keychain, under a name nothing else has. See <see cref="KeychainTestApp"/>
/// for how the items are removed and prompts prevented.
/// </summary>
[TestClass]
[TestCategory("KeyStore")]
[OSCondition(OperatingSystems.OSX)]
[SupportedOSPlatform("macos")]
public sealed class NativeKeychainTests
{
    private const ScriptChatProvider Provider = ScriptChatProvider.Claude;

    [TestMethod]
    public void SaveLoadClear_RoundTripsInTheRealKeychain()
    {
        using var app = new KeychainTestApp();
        using var otherApp = new KeychainTestApp();
        var store = KeychainApiKeyStore.ForApplication(app.Name);
        store.Load(Provider).Should().BeNull();
        store.Clear(Provider);

        store.Save(Provider, "first");
        store.Save(Provider, "sécond-ключ-🔑");
        store.Save(ScriptChatProvider.OpenAI, "openai-key");

        KeychainApiKeyStore.ForApplication(app.Name).Load(Provider).Should().Be("sécond-ключ-🔑");
        store.Load(Provider).Should().Be("sécond-ключ-🔑", "reading must not disturb what is stored");
        store.Load(ScriptChatProvider.OpenAI).Should().Be("openai-key");
        KeychainApiKeyStore.ForApplication(otherApp.Name).Load(Provider).Should().BeNull();

        store.Clear(Provider);
        store.Load(Provider).Should().BeNull();
        store.Load(ScriptChatProvider.OpenAI).Should().Be("openai-key");
    }

    /// <summary>
    /// macOS really refusing, rather than a fake saying so: Apple's own tool makes the item, and
    /// neither reads nor changes to it are allowed to anyone else.
    /// </summary>
    [TestMethod]
    public void ItemBelongingToAnotherProgram_IsReportedAsRefusedAndNeverAsSaved()
    {
        using var app = new KeychainTestApp();
        string[] item = ["-s", $"{app.Name}.scriptchat", "-a", "Claude"];
        var store = KeychainApiKeyStore.ForApplication(app.Name);

        // Fails here if the keychain is locked, because the tool, unlike this process, could ask.
        store.Save(Provider, "a-key");
        store.Clear(Provider);

        try
        {
            RunSecurityTool(["add-generic-password", .. item, "-w", "dummy"]);

            ((Action)(() => store.Load(Provider))).Should().Throw<UnauthorizedAccessException>();
            ((Action)(() => store.Save(Provider, "a-key"))).Should().Throw<UnauthorizedAccessException>();
            ((Action)(() => store.Clear(Provider))).Should().Throw<UnauthorizedAccessException>();
        }
        finally
        {
            RunSecurityTool(["delete-generic-password", .. item]);
        }
    }

    private static void RunSecurityTool(string[] arguments)
    {
        var start = new ProcessStartInfo("/usr/bin/security", arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        using var tool = Process.Start(start)!;
        if (!tool.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            tool.Kill();
            Assert.Fail("The security tool did not finish.");
        }

        tool.ExitCode.Should().Be(0);
    }
}
