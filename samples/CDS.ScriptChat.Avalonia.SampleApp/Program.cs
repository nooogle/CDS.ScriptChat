using Avalonia;

namespace CDS.ScriptChat.SampleApp;

/// <summary>Entry point for the sample app.</summary>
internal static class Program
{
    /// <summary>Builds the app. Also used by the XAML previewer.</summary>
    /// <returns>The configured app.</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont();

    /// <summary>Runs the sample.</summary>
    /// <param name="args">Not used.</param>
    [STAThread]
    private static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
}
