using Avalonia;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>A host app with a theme and nothing else, as an adopter's would be before any changes.</summary>
internal sealed class TestApp : Application
{
    /// <summary>Found by name by <see cref="HeadlessUnitTestSession"/>.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize() => Styles.Add(new FluentTheme());

    public static void UseTheme(bool fluent2, bool dark)
    {
        Current!.Styles[0] = fluent2 ? new Fluent2Theme() : new FluentTheme();
        Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }
}
