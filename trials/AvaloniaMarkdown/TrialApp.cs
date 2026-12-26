using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;

namespace AvaloniaMarkdownTrial;

/// <summary>The app shell: only the host's Fluent theme, as an adopter's app would have.</summary>
internal sealed class TrialApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new TrialWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Swaps the application theme while it is running.</summary>
    public static void UseFluent2(bool fluent2)
    {
        Current!.Styles[0] = fluent2 ? new Fluent2Theme() : new FluentTheme();
    }

    /// <summary>The Markdown styles, for a control to include itself so a host need not edit App.axaml.</summary>
    public static IEnumerable<IStyle> MarkdownStyles() =>
        new[] { "MarkdownTheme", "ChatTheme" }.Select(name => new StyleInclude((Uri?)null)
        {
            Source = new Uri($"avares://MarkView.Avalonia/Themes/{name}.axaml"),
        });

    public static AppBuilder BuildHeadless() => AppBuilder.Configure<TrialApp>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    /// <summary>Found by name by <see cref="HeadlessUnitTestSession"/>.</summary>
    public static AppBuilder BuildAvaloniaApp() => BuildHeadless();

    public static AppBuilder BuildDesktop() => AppBuilder.Configure<TrialApp>()
        .UsePlatformDetect()
        .WithInterFont();
}
