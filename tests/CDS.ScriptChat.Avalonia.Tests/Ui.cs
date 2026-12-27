using System.Runtime.CompilerServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CDS.ScriptChat.Core;

using MarkView.Avalonia;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Runs tests on the one headless UI thread, and drives windows the way a user would.</summary>
[TestClass]
public static class Ui
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(30);
    private static HeadlessUnitTestSession? s_session;

    /// <summary>Every theme the panel supports: Fluent and Fluent2, light and dark.</summary>
    public static IEnumerable<object[]> Themes { get; } =
        [[false, false], [false, true], [true, false], [true, true]];

    [AssemblyInitialize]
    public static void Start(TestContext context)
    {
        // A settings panel fetches the live model list as soon as it has a key, so without this
        // every test that loads one would call a real provider.
        ScriptChatSettingsController.DefaultModelListSource =
            (_, _, _) => Task.FromResult<IReadOnlyList<ScriptChatModelInfo>>([]);
        s_session = HeadlessUnitTestSession.StartNew(typeof(TestApp));
    }

    [AssemblyCleanup]
    public static void Stop() => s_session?.Dispose();

    /// <summary>Runs a test on the UI thread, with every process-wide setting back at its default.</summary>
    public static Task RunAsync(Func<Task> test) => RunAsync(false, false, test);

    public static async Task RunAsync(bool fluent2, bool dark, Func<Task> test)
    {
        try
        {
            await s_session!.Dispatch(
                async () =>
                {
                    Logger.Sink = null;
                    MarkdownViewerDefaults.UrlTransform = null;
                    MarkdownViewerDefaults.Extensions.Clear();
                    TestApp.UseTheme(fluent2, dark);

                    await test();
                    return true;
                },
                CancellationToken.None).WaitAsync(s_limit);
        }
        finally
        {
            // Gets off the UI thread. The session completes its task there, so whatever MSTest does
            // next would run on it too, and after the last test that is waiting for it to stop.
            await Task.Yield();
        }
    }

    public static Window Show(Control content, double width = 420, double height = 700)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Settle();
        return window;
    }

    /// <summary>Lets layout, bindings and drawing catch up.</summary>
    public static void Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    public static async Task WaitUntilAsync(
        Func<bool> condition,
        [CallerArgumentExpression(nameof(condition))] string? what = null)
    {
        for (var i = 0; i < 500; i++)
        {
            Settle();

            if (condition()) { return; }

            await Task.Delay(10);
        }

        throw new TimeoutException($"Still waiting for: {what}");
    }

    public static T Find<T>(this Visual root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    public static IEnumerable<T> All<T>(this Visual root) => root.GetVisualDescendants().OfType<T>();

    public static Point PointIn(this Window window, Visual target, double x, double y) =>
        target.TranslatePoint(new Point(x, y), window)!.Value;

    public static void Click(this Window window, Point point)
    {
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Settle();
    }

    public static void Click(this Window window, Control target) =>
        window.Click(window.PointIn(target, target.Bounds.Width / 2, target.Bounds.Height / 2));

    public static void Drag(this Window window, Point from, Point to)
    {
        window.MouseMove(from);
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + ((to - from) / 2), RawInputModifiers.LeftMouseButton);
        window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        window.MouseUp(to, MouseButton.Left);
        Settle();
    }

    public static void Press(this Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Settle();
    }

    /// <summary>
    /// The modifier for copy, paste and select all. Asked of the platform, because the headless one
    /// uses Ctrl even on a Mac.
    /// </summary>
    public static RawInputModifiers CommandKey =>
        (RawInputModifiers)Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers;

    /// <summary>Where some text is on screen, so that a test can click or drag it.</summary>
    public static Point PointOfText(this Window window, Visual root, string text)
    {
        foreach (var block in root.All<TextBlock>())
        {
            var index = PlainText(block).IndexOf(text, StringComparison.Ordinal);
            if (index < 0) { continue; }

            var bounds = block.TextLayout.HitTestTextPosition(index);
            return window.PointIn(block, bounds.X + 1 + block.Padding.Left, bounds.Center.Y + block.Padding.Top);
        }

        throw new InvalidOperationException($"'{text}' is not shown.");
    }

    public static bool Shows(this Visual root, string text) =>
        root.All<TextBlock>().Any(b => b.IsEffectivelyVisible && PlainText(b).Contains(text, StringComparison.Ordinal));

    private static string PlainText(TextBlock block) =>
        block.Inlines is { Count: > 0 } inlines ? string.Concat(inlines.Select(PlainText)) : block.Text ?? "";

    private static string PlainText(Inline inline) => inline switch
    {
        Run run => run.Text ?? "",
        Span span => string.Concat(span.Inlines.Select(PlainText)),
        LineBreak => Environment.NewLine,
        _ => "\uFFFC",
    };
}
