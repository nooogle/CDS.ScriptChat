using Avalonia;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.TestHost.Logging;

using Microsoft.Extensions.Logging;

namespace CDS.ScriptChat.TestHost;

/// <summary>Entry point for the test host.</summary>
internal static class Program
{
    /// <summary>The name this host keeps its stored keys and its logs under.</summary>
    public const string ApplicationName = "CDS.ScriptChat.TestHost";

    /// <summary>Builds the app. Also used by the XAML previewer.</summary>
    /// <returns>The configured app.</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont();

    /// <summary>Runs the test host.</summary>
    /// <param name="args">
    /// <c>--demo=markdown</c> or <c>--demo=patch</c> starts with a canned conversation. Neither reads
    /// the user's saved key or remembered provider.
    /// </param>
    [STAThread]
    private static void Main(string[] args)
    {
        using var csvProvider = new CsvLoggerProvider(CsvLoggerProvider.BuildRunLogPath(ApplicationName));
        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            // The library has no message at any level that holds content (D17), so a lower level
            // would add detail but never a prompt, reply, script or key.
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(csvProvider);
            builder.AddDebug();
        });

        var demo = args.Contains("--demo=markdown") ? DemoConversation.Markdown
            : args.Contains("--demo=patch") ? DemoConversation.Patch
            : DemoConversation.None;

        App.CreateMainWindow = () => new MainWindow(
            loggerFactory,
            csvProvider.FilePath,
            demo == DemoConversation.None ? CreateKeyStore(loggerFactory) : null,
            demo,
            demo == DemoConversation.None ? ProviderChoiceFile.ForApplication(ApplicationName) : null);

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// What <c>ScriptChatHostPanel.UseStoredKey</c> chooses for itself. This host uses the inner
    /// panels directly, so it has to choose.
    /// </summary>
    private static IApiKeyStore? CreateKeyStore(ILoggerFactory loggerFactory)
    {
        if (OperatingSystem.IsWindows())
        {
            return DpapiApiKeyStore.ForApplication(ApplicationName, loggerFactory.CreateLogger<DpapiApiKeyStore>());
        }

        return OperatingSystem.IsMacOS()
            ? KeychainApiKeyStore.ForApplication(ApplicationName, loggerFactory.CreateLogger<KeychainApiKeyStore>())
            : null;
    }
}
