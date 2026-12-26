using Avalonia;
using Avalonia.Headless;

namespace AvaloniaMarkdownTrial;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--check", var group]) { return RunHeadless(() => Checks.RunAsync(group)); }
        if (args is ["--shots", var folder]) { return RunHeadless(() => Screenshots.RunAsync(folder)); }

        return TrialApp.BuildDesktop().StartWithClassicDesktopLifetime(args);
    }

    private static int RunHeadless(Func<Task<int>> work)
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(TrialApp));
        return session.Dispatch(work, CancellationToken.None).GetAwaiter().GetResult();
    }
}
