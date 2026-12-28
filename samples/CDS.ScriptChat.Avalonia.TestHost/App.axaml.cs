using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace CDS.ScriptChat.TestHost;

/// <summary>The test host application.</summary>
public partial class App : Application
{
    /// <summary>
    /// Gets or sets what makes the main window. Set by <see cref="Program"/>, because Avalonia
    /// creates this class itself.
    /// </summary>
    internal static Func<Window>? CreateMainWindow { get; set; }

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = CreateMainWindow?.Invoke();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
