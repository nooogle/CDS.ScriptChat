using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.TestHost;

/// <summary>
/// Remembers the provider and model last applied, in a two-line text file. Shared by both test hosts.
/// </summary>
/// <remarks>
/// <c>ScriptChatHostPanel.UseStoredKey</c> does this for an ordinary app. These hosts use the inner
/// panels directly, so they do it themselves. The API key is never written here.
/// </remarks>
/// <param name="path">The file to use.</param>
internal sealed class ProviderChoiceFile(string path)
{
    /// <summary>Gets the file for a host application, beside its logs.</summary>
    /// <param name="applicationName">The host application's name.</param>
    /// <returns>The file, which may not exist yet.</returns>
    public static ProviderChoiceFile ForApplication(string applicationName) => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        applicationName,
        "provider.txt"));

    /// <summary>Reads the remembered choice.</summary>
    /// <returns>The provider and model, or <see langword="null"/> when there is none that can be used.</returns>
    public ScriptChatProviderPreference? Load()
    {
        try
        {
            return File.Exists(path)
                && File.ReadAllLines(path) is [var provider, var modelId, ..]
                && Enum.TryParse<ScriptChatProvider>(provider, out var known)
                && Enum.IsDefined(known)
                    ? new ScriptChatProviderPreference(known, modelId)
                    : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Remembers a choice. Failing to is not reported, because the chat still works.</summary>
    /// <param name="options">What was applied.</param>
    public void Save(ScriptChatClientOptions options)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, [options.Provider.ToString(), options.ModelId]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
