using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("Factory")]
public sealed class ScriptChatClientFactoryTests
{
    [TestMethod]
    public void Create_ClaudeWithValidOptions_ReturnsAClient()
    {
        var options = new ScriptChatClientOptions
        {
            Provider = ScriptChatProvider.Claude,
            ApiKey = "sk-ant-not-a-real-key",
            ModelId = ScriptChatModels.ClaudeDefault,
        };

        using var client = ScriptChatClientFactory.Create(options);

        client.Should().NotBeNull();
    }

    [TestMethod]
    public void Create_OpenAIWithValidOptions_ReturnsAClient()
    {
        var options = new ScriptChatClientOptions
        {
            Provider = ScriptChatProvider.OpenAI,
            ApiKey = "sk-not-a-real-key",
            ModelId = ScriptChatModels.DefaultForProvider(ScriptChatProvider.OpenAI),
        };

        using var client = ScriptChatClientFactory.Create(options);

        client.Should().NotBeNull();
    }

    [TestMethod]
    [DataRow(ScriptChatProvider.Claude)]
    [DataRow(ScriptChatProvider.OpenAI)]
    public void Create_NoApiKey_ThrowsSoTheFeatureStaysInert(ScriptChatProvider provider)
    {
        var options = new ScriptChatClientOptions
        {
            Provider = provider,
            ApiKey = "   ",
            ModelId = ScriptChatModels.DefaultForProvider(provider),
        };

        var act = () => ScriptChatClientFactory.Create(options);

        act.Should().Throw<ArgumentException>().WithMessage("*bring-your-own-key*");
    }

    [TestMethod]
    [DataRow(ScriptChatProvider.Claude)]
    [DataRow(ScriptChatProvider.OpenAI)]
    public void Create_NoModelId_Throws(ScriptChatProvider provider)
    {
        var options = new ScriptChatClientOptions
        {
            Provider = provider,
            ApiKey = "sk-not-a-real-key",
            ModelId = "",
        };

        var act = () => ScriptChatClientFactory.Create(options);

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    [DataRow(ScriptChatProvider.Claude)]
    [DataRow(ScriptChatProvider.OpenAI)]
    public void Create_NonPositiveMaxOutputTokens_Throws(ScriptChatProvider provider)
    {
        var options = new ScriptChatClientOptions
        {
            Provider = provider,
            ApiKey = "sk-not-a-real-key",
            ModelId = ScriptChatModels.DefaultForProvider(provider),
            MaxOutputTokens = 0,
        };

        var act = () => ScriptChatClientFactory.Create(options);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void Create_Grok_ThrowsNotSupported()
    {
        var options = new ScriptChatClientOptions
        {
            Provider = ScriptChatProvider.Grok,
            ApiKey = "not-a-real-key",
            ModelId = ScriptChatModels.DefaultForProvider(ScriptChatProvider.Grok),
        };

        var act = () => ScriptChatClientFactory.Create(options);

        act.Should().Throw<NotSupportedException>();
    }

    [TestMethod]
    public void DefaultForProvider_Claude_IsOpus()
    {
        ScriptChatModels.DefaultForProvider(ScriptChatProvider.Claude)
            .Should().Be("claude-opus-5-6");
    }
}
