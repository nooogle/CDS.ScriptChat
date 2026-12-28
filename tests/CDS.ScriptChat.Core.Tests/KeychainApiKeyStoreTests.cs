using System.Security.Cryptography;
using System.Text;

using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Covers what <see cref="KeychainApiKeyStore"/> makes of each result, on every platform.
/// <see cref="NativeKeychainTests"/> covers the real thing.
/// </summary>
[TestClass]
[TestCategory("KeyStore")]
public sealed class KeychainApiKeyStoreTests
{
    private const string Key = "sk-ant-not-a-real-key-0123456789";
    private const ScriptChatProvider Provider = ScriptChatProvider.Claude;

    private readonly FakeKeychain _keychain = new();
    private readonly CapturingLoggerProvider _logs = new();

    [TestMethod]
    public void SaveLoadClear_RoundTripsOneItemPerApplicationAndProvider()
    {
        var store = CreateStore();
        var other = CreateStore("Other App");

        store.Load(Provider).Should().BeNull();
        store.Save(Provider, "first");
        store.Save(Provider, Key);
        store.Save(ScriptChatProvider.OpenAI, "openai-key");
        other.Save(Provider, "other-key");

        store.Load(Provider).Should().Be(Key);
        store.Load(ScriptChatProvider.OpenAI).Should().Be("openai-key");
        other.Load(Provider).Should().Be("other-key");
        _keychain.Items.Keys.Should().BeEquivalentTo(
        [
            ("My App.scriptchat", "Claude"),
            ("My App.scriptchat", "OpenAI"),
            ("Other App.scriptchat", "Claude"),
        ]);
        _keychain.Labels.Should().Contain("My App – Claude API key");

        store.Clear(Provider);
        store.Clear(Provider);
        store.Load(Provider).Should().BeNull();
        other.Load(Provider).Should().Be("other-key");
    }

    [TestMethod]
    [DataRow(-128, true, DisplayName = "prompt cancelled")]
    [DataRow(-25293, true, DisplayName = "denied")]
    [DataRow(-25244, true, DisplayName = "another program's item")]
    [DataRow(-25308, true, DisplayName = "locked, nobody to ask")]
    [DataRow(-25315, true, DisplayName = "prompt needed")]
    [DataRow(-25291, false, DisplayName = "no keychain")]
    [DataRow(-34018, false, DisplayName = "missing entitlement")]
    public void AnyFailure_ThrowsWhatTheControllersExpectAndLogsTheCode(int status, bool refused)
    {
        var store = CreateStore();
        _keychain.ReadStatus = _keychain.AddStatus = _keychain.DeleteStatus = status;

        ShouldFail(() => store.Load(Provider));
        ShouldFail(() => store.Save(Provider, Key));
        ShouldFail(() => store.Clear(Provider));

        _keychain.DeleteStatus = 0;
        ShouldFail(() => store.Save(Provider, Key));

        _logs.Entries.Should().HaveCount(4).And.OnlyContain(e =>
            e.EventId.Name == "KeychainFailed" && e.Message.Contains($"Status={status}") && e.Exception == null);

        void ShouldFail(Action act)
        {
            var thrown = act.Should().Throw<Exception>().Which;
            thrown.Should().BeOfType(refused ? typeof(UnauthorizedAccessException) : typeof(IOException));
            thrown.HResult.Should().Be(status);
            thrown.ToString().Should().NotContain(Key);
        }
    }

    [TestMethod]
    public void Save_PreviousItemCannotBeRemoved_LeavesItAlone()
    {
        var store = CreateStore();
        store.Save(Provider, "previous");
        _keychain.DeleteStatus = KeychainStatus.AuthFailed;

        ((Action)(() => store.Save(Provider, Key))).Should().Throw<UnauthorizedAccessException>();

        store.Load(Provider).Should().Be("previous");
    }

    [TestMethod]
    [DataRow(new byte[] { 0x73, 0x6B, 0xFF }, DisplayName = "not text")]
    [DataRow(new byte[0], DisplayName = "empty")]
    public void Load_ItemIsNotAKey_SaysItCannotBeReadWithoutQuotingIt(byte[] item)
    {
        _keychain.Items[("My App.scriptchat", "Claude")] = item;

        var thrown = ((Action)(() => CreateStore().Load(Provider))).Should().Throw<CryptographicException>().Which;

        thrown.InnerException.Should().BeNull("the decoder's exception holds some of the bytes");
        _logs.Entries.Should().ContainSingle().Which.EventId.Name.Should().Be("KeychainItemUnreadable");
        _keychain.Buffers.Should().OnlyContain(buffer => buffer.All(b => b == 0));
    }

    [TestMethod]
    public void Save_KeyIsNotValidText_KeepsThePreviousOneAndQuotesNothing()
    {
        var store = CreateStore();
        store.Save(Provider, "previous");

        var thrown = ((Action)(() => store.Save(Provider, "sk-\uD83D-key"))).Should().Throw<ArgumentException>().Which;

        thrown.Should().NotBeOfType<EncoderFallbackException>("it holds part of the key");
        thrown.InnerException.Should().BeNull();
        thrown.Message.Should().NotContainEquivalentOf("D83D");
        store.Load(Provider).Should().Be("previous");
    }

    [TestMethod]
    public void EveryBuffer_IsClearedWhetherOrNotTheCallSucceeds()
    {
        var store = CreateStore();
        store.Save(Provider, Key);
        store.Load(Provider);
        _keychain.AddStatus = KeychainStatus.AuthFailed;
        ((Action)(() => store.Save(Provider, Key))).Should().Throw<UnauthorizedAccessException>();

        _keychain.Buffers.Should().HaveCount(3);
        _keychain.Buffers.Should().OnlyContain(buffer => buffer.Length == Encoding.UTF8.GetByteCount(Key) && buffer.All(b => b == 0));
    }

    [TestMethod]
    public void Logging_RecordsLengthsAndNeverTheKey()
    {
        var store = CreateStore();
        store.Load(Provider);
        store.Save(Provider, Key);
        store.Load(Provider);
        store.Clear(Provider);

        _logs.Entries.Select(e => e.EventId.Name).Should().Equal("ApiKeyNotStored", "ApiKeySaved", "ApiKeyLoaded", "ApiKeyCleared");
        _logs.Entries.Should().Contain(e => e.Message.Contains($"Length={Key.Length}"));
        _logs.Entries.Should().NotContain(e => e.ToString().Contains(Key));
    }

    [TestMethod]
    [DataRow(-128)]
    [DataRow(-25293)]
    [DataRow(-25308)]
    [DataRow(-25291)]
    public void HostAtStartup_KeychainFails_SwitchesOffAndPointsAtTheSettings(int status)
    {
        _keychain.ReadStatus = status;
        using var chat = new ScriptChatController();
        using var host = new ScriptChatHostController(chat);

        host.UseStoredKey(CreateStore(), () => null, _ => { });

        chat.StatusText.Should().Be("The stored API key could not be read. Choose Settings… to enter it again.");
    }

    [TestMethod]
    [DataRow(-128, "Access was refused.")]
    [DataRow(-25293, "Access was refused.")]
    [DataRow(-25291, "The key store failed.")]
    public void Settings_KeychainFails_NeverClaimsToHaveSavedOrRemovedTheKey(int status, string reason)
    {
        _keychain.ReadStatus = _keychain.AddStatus = _keychain.DeleteStatus = status;
        using var controller = new ScriptChatSettingsController { ModelListSource = (_, _, _) => Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]) };
        var applied = false;
        controller.ConfigurationApplied += (_, _) => applied = true;

        controller.KeyStore = CreateStore();
        controller.StatusText.Should().Be("Could not read the stored key. Enter it again.");

        controller.SelectedProvider = ScriptChatProvider.OpenAI;
        controller.StatusText.Should().Be("Could not read the stored key. Enter it again.", "the empty box needs explaining for this provider too");

        controller.ApiKey = Key;
        controller.Apply();
        controller.StatusText.Should().Be($"Could not store the key, so it was not applied. {reason} A key stored earlier may have been removed.");
        controller.ApiKey.Should().Be(Key, "the user should not have to enter it again");
        applied.Should().BeFalse();

        controller.ForgetKey();
        controller.StatusText.Should().Be($"Could not remove the stored key. {reason}");
    }

    [TestMethod]
    public void InvalidArguments_Throw()
    {
        ((Action)(() => CreateStore(" "))).Should().Throw<ArgumentException>();
        ((Action)(() => CreateStore().Save(Provider, " "))).Should().Throw<ArgumentException>();
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public void ForApplication_NotOnMacOS_Throws()
    {
#pragma warning disable CA1416 // The point of the test.
        ((Action)(() => KeychainApiKeyStore.ForApplication("My App"))).Should().Throw<PlatformNotSupportedException>();
#pragma warning restore CA1416
    }

    private KeychainApiKeyStore CreateStore(string applicationName = "My App") =>
        new(_keychain, applicationName, _logs.CreateLogger("test"));
}
