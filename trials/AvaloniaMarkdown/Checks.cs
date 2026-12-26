using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Net;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Markdig;
using MarkView.Avalonia;
using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;

namespace AvaloniaMarkdownTrial;

/// <summary>Automated checks. Each prints PASS, FAIL or a measurement.</summary>
internal static class Checks
{
    private const string Marker = "zebra";
    private static int s_failures;

    public static async Task<int> RunAsync(string group)
    {
        switch (group)
        {
            case "privacy": await PrivacyAsync(); break;
            case "ui": await UiAsync(); break;
            case "long": await LongAsync(); break;
            default: throw new ArgumentException($"Unknown group '{group}'.");
        }

        Console.WriteLine($"{group}: {s_failures} failed");
        return s_failures;
    }

    private static void Check(string name, bool passed, object? detail = null)
    {
        if (!passed) { s_failures++; }
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")}  {name}{(detail is null ? "" : $"  [{detail}]")}");
    }

    private static void Info(string name, object? value) => Console.WriteLine($"INFO  {name}: {value}");

    // ---- Privacy -------------------------------------------------------------------------------

    private static string Hostile(string origin, string file) => $"""
        {Marker} ![a]({origin}/md.png) ![b][ref] [![c]({origin}/linked.png)](https://example.com/{Marker})

        <img src="{origin}/html.png"> <picture><source srcset="{origin}/src.png"><img src="{origin}/pic.png"></picture>

        <div align="center"><img src="{origin}/div.png"></div>

        <video src="{origin}/v.mp4"></video><iframe src="{origin}/frame"></iframe><link rel="stylesheet" href="{origin}/s.css">

        ![svg]({origin}/x.svg) ![theme]({origin}/t.png#gh-light-mode-only) ![sized]({origin}/s.png =40x40)

        ![local]({new Uri(file).AbsoluteUri}) ![rooted]({file.Replace('\\', '/')}) ![data](data:image/png;base64,{Png})

        ![yt](https://youtu.be/dQw4w9WgXcQ)

        | ![cell]({origin}/cell.png) | b |
        |---|---|
        | <img src="{origin}/cell2.png"> | [x]({origin}/link-only) |

        ```mermaid
        graph LR; A-->B
        ```

        [ref]: {origin}/ref.png
        """;

    // One opaque pixel.
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private static async Task PrivacyAsync()
    {
        using var server = new Canary();
        using var network = new NetworkEvents();
        var log = new CapturingSink();
        Logger.Sink = log;
        var trace = new CapturingTrace();
        Trace.Listeners.Add(trace);

        var file = Path.Combine(Path.GetTempPath(), $"cds-trial-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(file, Convert.FromBase64String(Png));
        try
        {
            var hostile = Hostile(server.Origin, file);

            // Control: MarkView as it comes. If this fetched nothing, the test below would prove nothing.
            var plain = new MarkdownViewer { Markdown = hostile };
            await ShowBrieflyAsync(plain);
            Check("control: default viewer DOES fetch remote images", server.Requests.Count > 0, $"{server.Requests.Count} requests");
            Check("control: default viewer DOES load local and data images", LoadedImages(plain) > 0, $"{LoadedImages(plain)} drawn");
            Check("control: network events are seen", network.Count > 0, network.Count);

            // Our settings, with a host that has set hostile-friendly global defaults.
            server.Requests.Clear();
            network.Reset();
            log.Lines.Clear();
            trace.Lines.Clear();
            MarkdownViewerDefaults.UrlTransform = (url, _) => url;
            var host = new HostExtension();
            MarkdownViewerDefaults.Extensions.Add(host);
            MarkdownViewerDefaults.ClearImageCache();
            var links = new List<string>();
            var safe = SafeMarkdown.Create(links.Add);
            safe.Markdown = hostile;
            var window = await ShowAsync(safe);
            Check("no request reaches the server", server.Requests.IsEmpty, server.Requests.Count);
            Check("no HTTP, socket or DNS activity", network.Count == 0, network.Count);
            Check("no image of any kind is drawn", LoadedImages(safe) == 0);
            Check("control: the host's extension did run on our viewer", host.Registered);

            for (var y = 5; y < 700; y += 6)
            {
                for (var x = 5; x < 380; x += 25) { window.MouseMove(new Point(x, y)); }
            }

            for (var i = 0; i < 20; i++) { window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None); }
            await Screenshots.SettleAsync();
            Check("hovering and tabbing open no link", links.Count == 0, links.Count);
            window.Close();

            using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) })
            {
                using var reply = await client.GetAsync(server.Origin + "/still-listening");
                Check("control: the server was still listening", server.Requests.Contains("/still-listening"));
            }

            await LinksAsync(links);

            // Deeper than Markdig allows, so the parser throws and MarkView logs it.
            safe = SafeMarkdown.Create(links.Add);
            safe.Markdown = new string('>', 200) + " " + Marker;
            await ShowBrieflyAsync(safe);
            Info("Avalonia log lines captured", log.Lines.Count);
            foreach (var line in log.Lines.Distinct().Take(5)) { Info("  sample", line.ReplaceLineEndings(" ")[..Math.Min(150, line.Length)]); }
            foreach (var leak in log.Lines.Where(l => l.Contains(Marker)).GroupBy(l => string.Join(' ', l.Split(' ').Take(3))))
            {
                Info("  reply text logged by", $"{leak.Key} x{leak.Count()}: {leak.First().ReplaceLineEndings(" ")[..Math.Min(200, leak.First().Length)]}");
            }

            Check("no reply text in Avalonia's log above Verbose", !log.Lines.Any(l => l.Contains(Marker) && !l.StartsWith("Verbose")));
            Check("no reply text in Avalonia's log at Verbose", !log.Lines.Any(l => l.Contains(Marker)));
            Check("no reply text in Trace output", !trace.Lines.Any(l => l.Contains(Marker)));

            await ApiKeyAsync(log);
            await DiskAsync(hostile);
            await LauncherLeakAsync();
            await HugeAsync();
        }
        finally
        {
            File.Delete(file);
            MarkdownViewerDefaults.UrlTransform = null;
            MarkdownViewerDefaults.Extensions.Clear();
        }
    }

    private static async Task LinksAsync(List<string> links)
    {
        links.Clear();
        var viewer = SafeMarkdown.Create(links.Add);
        viewer.Markdown = """
            [web](https://example.com/ok)

            [script](javascript:alert(1)) [file](file:///C:/Windows/System32/calc.exe) [settings](ms-settings:about) [unc](\\\\server\share\a.exe) [relative](calc.exe) [mail](mailto:a@example.com)
            """;
        var window = await ShowAsync(viewer);
        foreach (var word in new[] { "script", "file", "settings", "unc", "relative", "mail" }) { ClickText(window, viewer, word); }
        await Screenshots.SettleAsync();
        Check("javascript, file, ms-settings, UNC, relative and mail links do nothing", links.Count == 0, string.Join(", ", links));
        ClickText(window, viewer, "web");
        await Screenshots.SettleAsync();
        Check("one click on a web link raises it once", links is ["https://example.com/ok"], string.Join(", ", links));
        window.Close();
    }

    /// <summary>The same Avalonia logging, for a box like the one the settings panel needs.</summary>
    private static async Task ApiKeyAsync(CapturingSink log)
    {
        log.Lines.Clear();
        var box = new TextBox { PasswordChar = '*' };
        var window = await ShowAsync(box);
        box.Focus();
        window.KeyTextInput("sk-secret");
        await Screenshots.SettleAsync();
        Info("a masked TextBox (no MarkView) puts its text in Avalonia's Verbose log", log.Lines.Any(l => l.Contains("sk-secret")));
        foreach (var line in log.Lines.Where(l => l.Contains("sk-secret")).Take(2)) { Info("  sample", line[..Math.Min(170, line.Length)]); }
        window.Close();
    }

    private static async Task DiskAsync(string hostile)
    {
        if (!OperatingSystem.IsWindows()) { Info("disk writes", "not measured on this OS"); return; }

        await ShowBrieflyAsync(new TranscriptView(SampleReplies.Conversation, virtualise: false));
        GetProcessIoCounters(Process.GetCurrentProcess().Handle, out var before);
        for (var i = 0; i < 5; i++)
        {
            await ShowBrieflyAsync(new TranscriptView([new Turn("a", hostile + i), .. SampleReplies.Conversation], virtualise: false));
        }

        GetProcessIoCounters(Process.GetCurrentProcess().Handle, out var after);
        Check("process writes no bytes while showing 5 conversations", after.WriteBytes == before.WriteBytes, after.WriteBytes - before.WriteBytes);
    }

    /// <summary>Avalonia's ILauncher logs a failed launch with its exception. A missing file fails the
    /// same way as a URL with no handler, without Windows showing anything.</summary>
    private static Task LauncherLeakAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo($"cds-trial-missing-{Marker}.txt") { UseShellExecute = OperatingSystem.IsWindows() });
        }
        catch (Exception ex)
        {
            Info("the exception Avalonia's launcher would log contains the target", ex.ToString().Contains(Marker));
        }

        return Task.CompletedTask;
    }

    private static async Task HugeAsync()
    {
        foreach (var (name, text) in new[]
        {
            ("1 MB of prose", string.Concat(Enumerable.Repeat("Words and `code` and **bold** in a line.\n\n", 25_000))),
            ("200 KB on one line", new string('x', 200_000)),
            ("50,000 open brackets", new string('[', 50_000)),
            ("300-line script", "```csharp\n" + string.Concat(Enumerable.Repeat("var value = Compute(1, 2, 3);\n", 300)) + "```"),
            ("5,000-line code block", "```csharp\n" + string.Concat(Enumerable.Repeat("var value = Compute(1, 2, 3);\n", 5_000)) + "```"),
        })
        {
            var clock = Stopwatch.StartNew();
            var window = Screenshots.Open(new TranscriptView([new Turn("huge", text)], virtualise: false), 380, 700);
            window.UpdateLayout();
            Info($"time to show {name}", $"{clock.ElapsedMilliseconds} ms");
            window.Close();
        }
    }

    // ---- Selection, wheel, themes --------------------------------------------------------------

    private static async Task UiAsync()
    {
        var viewer = SafeMarkdown.Create(_ => { });
        viewer.Markdown = SampleReplies.Code;
        var window = await ShowAsync(viewer);
        var from = TextPoint(window, viewer, "Your blur");
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(TextPoint(window, viewer, "foreach"), RawInputModifiers.LeftMouseButton);
        window.MouseUp(TextPoint(window, viewer, "foreach"), MouseButton.Left);
        var selected = viewer.SelectedText;
        Check("dragging selects across prose and code", selected.StartsWith("Your blur") && selected.Contains("AdaptiveThreshold(grey"), $"{selected.Length} chars: {selected.ReplaceLineEndings("<NL>")}");
        Check("a wrapped code line is copied as one line", selected.Contains("blockSize: 31, c: 7);") && !selected.Contains("maxValue:\n"));

        viewer.Focus();
        var modifier = OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;
        window.KeyPressQwerty(PhysicalKey.A, modifier);
        window.KeyPressQwerty(PhysicalKey.C, modifier);
        await Screenshots.SettleAsync();
        var copied = await window.Clipboard!.TryGetTextAsync();
        Check("Ctrl/Cmd+A then C copies the whole reply", copied?.Contains("Console.WriteLine") == true && copied.Contains("List<int> written"), $"{copied?.Length} chars");

        var button = viewer.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("markdown-code-copy"));
        Click(window, button.TranslatePoint(new Point(8, 8), window)!.Value);
        await Screenshots.SettleAsync();
        copied = (await window.Clipboard!.TryGetTextAsync())?.ReplaceLineEndings("\n");
        Check("the copy button copies exactly the code", copied?.StartsWith("using var grey") == true && copied.TrimEnd().EndsWith('}'), $"{copied?.Length} chars");
        window.Close();

        await TableAsync();
        await WheelAsync();
        await ThemesAsync();
    }

    private static async Task TableAsync()
    {
        var viewer = SafeMarkdown.Create(_ => { });
        viewer.Markdown = SampleReplies.Table;
        var window = await ShowAsync(viewer);
        viewer.SelectAll();
        Check("table cells copy tab-separated", viewer.SelectedText.Contains("Threshold\t0.4 ms\tUniform only"),
            viewer.SelectedText.Replace("\t", "<TAB>").Replace("\n", "<NL>"));

        var grid = viewer.GetVisualDescendants().OfType<Grid>().Last(g => g.Classes.Contains("markdown-table"));
        var bar = grid.GetVisualParent()!.GetVisualChildren().OfType<ScrollBar>().Single();
        Check("a five-column table scrolls sideways", bar.IsVisible, $"{bar.Maximum:0} px hidden");
        window.MouseWheel(grid.TranslatePoint(new Point(40, 40), window)!.Value, new Vector(-2, 0));
        await Screenshots.SettleAsync();
        Check("a sideways wheel or trackpad scrolls the table", bar.Value > 0, bar.Value);

        bar.Value = 0;
        viewer.ClearSelection();
        await Screenshots.SettleAsync();
        var thumb = bar.GetVisualDescendants().OfType<Thumb>().First();
        var grip = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
        window.MouseMove(grip);
        window.MouseDown(grip, MouseButton.Left);
        window.MouseMove(grip + new Vector(30, 0), RawInputModifiers.LeftMouseButton);
        window.MouseMove(grip + new Vector(60, 0), RawInputModifiers.LeftMouseButton);
        window.MouseUp(grip + new Vector(60, 0), MouseButton.Left);
        await Screenshots.SettleAsync();
        Check("dragging the table's scroll bar scrolls it and selects nothing", bar.Value > 0 && !viewer.HasSelection,
            $"offset {bar.Value:0}, text selected: {viewer.HasSelection}");

        bar.Value = bar.Maximum;
        await Screenshots.SettleAsync();
        var start = TextPoint(window, viewer, "Backlit");
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(TextPoint(window, viewer, "Documentation"), RawInputModifiers.LeftMouseButton);
        window.MouseUp(TextPoint(window, viewer, "Documentation"), MouseButton.Left);
        Check("selecting works in a table that is scrolled sideways", viewer.SelectedText.StartsWith("Backlit parts\nAdaptiveThreshold"),
            viewer.SelectedText.Replace("\t", "<TAB>").Replace("\n", "<NL>"));
        window.Close();
    }

    private static async Task WheelAsync()
    {
        var view = new TranscriptView(SampleReplies.Conversation, virtualise: false);
        var window = await ShowAsync(view, 420);
        var targets = new (string Name, Func<Visual> Find)[]
        {
            ("prose", () => view.GetVisualDescendants().OfType<MarkdownViewer>().ElementAt(1)),
            ("a code block", () => view.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("markdown-code-block"))),
            ("a diff", () => view.GetVisualDescendants().OfType<DiffView>().First()),
            ("a wide table", () => view.GetVisualDescendants().OfType<Grid>().Last(g => g.Classes.Contains("markdown-table"))),
        };
        foreach (var (name, find) in targets)
        {
            var target = find();
            view.Scroller.Offset = default;
            await Screenshots.SettleAsync();
            var top = target.TranslatePoint(new Point(30, 20), view.Scroller)!.Value.Y;
            view.Scroller.Offset = new Vector(0, Math.Max(0, top - 200));
            await Screenshots.SettleAsync();
            var before = view.Scroller.Offset.Y;
            window.MouseWheel(target.TranslatePoint(new Point(30, 20), window)!.Value, new Vector(0, -1));
            await Screenshots.SettleAsync();
            Check($"the wheel over {name} scrolls the transcript", view.Scroller.Offset.Y > before, view.Scroller.Offset.Y - before);

            before = view.Scroller.Offset.Y;
            window.MouseWheel(target.TranslatePoint(new Point(30, 20), window)!.Value, new Vector(-0.1, -1));
            await Screenshots.SettleAsync();
            Check($"a slightly slanted trackpad swipe over {name} scrolls the transcript", view.Scroller.Offset.Y > before, view.Scroller.Offset.Y - before);
        }

        window.Close();
    }

    private static async Task ThemesAsync()
    {
        var view = new TranscriptView(SampleReplies.Conversation, virtualise: false);
        var window = await ShowAsync(view);
        foreach (var fluent2 in new[] { false, true, false, true })
        {
            TrialApp.UseFluent2(fluent2);
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                Application.Current!.RequestedThemeVariant = variant;
                await Screenshots.SettleAsync();
                var text = view.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("markdown-paragraph"));
                Info($"{(fluent2 ? "Fluent2" : "Fluent ")} {variant.Key,-5}", $"text {Colour(text.Foreground)} on window {Colour(window.Background)}");
            }
        }

        window.Close();
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        var second = await ShowAsync(new TranscriptView(SampleReplies.Conversation, virtualise: false));
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        await Screenshots.SettleAsync();
        Info("Fluent2, window opened Light then switched to Dark", $"window {Colour(second.Background)}");
        second.Close();
        var fresh = await ShowAsync(new TranscriptView(SampleReplies.Conversation, virtualise: false));
        Info("Fluent2 Dark, window opened after the switch", $"window {Colour(fresh.Background)}");
        fresh.Close();
        TrialApp.UseFluent2(false);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    }

    private static string Colour(IBrush? brush) => brush is ISolidColorBrush solid ? solid.Color.ToString() : $"{brush}";

    // ---- Long conversation ---------------------------------------------------------------------

    private static async Task LongAsync()
    {
        await ShowBrieflyAsync(new TranscriptView(SampleReplies.Conversation, virtualise: false));
        foreach (var virtualise in new[] { false, true })
        {
            foreach (var count in new[] { 100, 300 })
            {
                await LongAsync(count, virtualise);
            }
        }
    }

    private static async Task LongAsync(int count, bool virtualise)
    {
        GC.Collect();
        var memory = GC.GetTotalMemory(true);
        var turns = new System.Collections.ObjectModel.ObservableCollection<Turn>(SampleReplies.Long(count));
        var view = new TranscriptView(turns, virtualise);
        var clock = Stopwatch.StartNew();
        var window = Screenshots.Open(view, 380, 700);
        window.UpdateLayout();
        var open = clock.ElapsedMilliseconds;
        await Screenshots.SettleAsync();
        memory = GC.GetTotalMemory(true) - memory;

        var frames = new List<double>();
        var extents = new HashSet<int>();
        for (var i = 0; i < 200; i++)
        {
            clock.Restart();
            view.Scroller.Offset += new Vector(0, 150);
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            frames.Add(clock.Elapsed.TotalMilliseconds);
            extents.Add((int)view.Scroller.Extent.Height);
        }

        frames.Sort();
        view.Scroller.ScrollToEnd();
        window.UpdateLayout();
        view.Scroller.ScrollToEnd();
        window.UpdateLayout();
        var short_ = view.Scroller.Extent.Height - view.Scroller.Viewport.Height - view.Scroller.Offset.Y;
        clock.Restart();
        turns.Add(SampleReplies.Conversation[1]);
        view.Scroller.ScrollToEnd();
        window.UpdateLayout();
        var add = clock.ElapsedMilliseconds;
        clock.Restart();
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var theme = clock.ElapsedMilliseconds;
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

        var selectionKept = SelectionSurvivesScrolling(view, window);
        Info($"{count} turns, {(virtualise ? "virtualised" : "all built  ")}",
            $"open {open} ms, {memory / 1048576} MB, scroll step median {frames[100]:0.0} / 95% {frames[190]:0.0} / worst {frames[^1]:0.0} ms, "
            + $"add a turn {add} ms, theme switch {theme} ms, height estimates {extents.Count}, {short_:0} px short of the end, selection survives scrolling away: {selectionKept}");
        window.Close();
    }

    private static bool SelectionSurvivesScrolling(TranscriptView view, Window window)
    {
        view.Scroller.Offset = default;
        window.UpdateLayout();
        view.GetVisualDescendants().OfType<MarkdownViewer>().First().SelectAll();
        view.Scroller.ScrollToEnd();
        window.UpdateLayout();
        view.Scroller.Offset = default;
        window.UpdateLayout();
        return view.GetVisualDescendants().OfType<MarkdownViewer>().First().HasSelection;
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private static async Task<Window> ShowAsync(Control content, double height = 1200)
    {
        var themed = new UserControl { Content = content };
        themed.Styles.AddRange(TrialApp.MarkdownStyles());
        var window = Screenshots.Open(themed, 380, height);
        await Screenshots.SettleAsync();
        return window;
    }

    private static async Task ShowBrieflyAsync(Control content)
    {
        var window = await ShowAsync(content);
        await Task.Delay(400);
        await Screenshots.SettleAsync();
        window.Close();
    }

    private static int LoadedImages(Visual root) => root.GetVisualDescendants().OfType<Image>().Count(i => i.Source is not null)
        + (root is MarkdownViewer { Content: Visual content } ? content.GetVisualDescendants().OfType<Image>().Count(i => i.Source is not null) : 0);

    private static void ClickText(Window window, Visual root, string text) => Click(window, TextPoint(window, root, text));

    private static void Click(Window window, Point point)
    {
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static Point TextPoint(Window window, Visual root, string text)
    {
        foreach (var block in root.GetVisualDescendants().OfType<TextBlock>())
        {
            var index = PlainText(block).IndexOf(text, StringComparison.Ordinal);
            if (index < 0) { continue; }
            var bounds = block.TextLayout.HitTestTextPosition(index);
            return block.TranslatePoint(new Point(bounds.X + 1 + block.Padding.Left, bounds.Center.Y + block.Padding.Top), window)!.Value;
        }

        throw new InvalidOperationException($"'{text}' is not shown.");
    }

    private static string PlainText(TextBlock block) =>
        block.Inlines is { Count: > 0 } inlines ? string.Concat(inlines.Select(PlainText)) : block.Text ?? "";

    private static string PlainText(Inline inline) => inline switch
    {
        Run run => run.Text ?? "",
        Span span => string.Concat(span.Inlines.Select(PlainText)),
        LineBreak => Environment.NewLine,
        _ => "\uFFFC",
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

    /// <summary>A local web server that records every request.</summary>
    private sealed class Canary : IDisposable
    {
        private readonly HttpListener _listener = new();

        public Canary()
        {
            using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            Origin = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}";
            probe.Stop();
            _listener.Prefixes.Add(Origin + "/");
            _listener.Start();
            _ = Task.Run(ServeAsync);
        }

        public string Origin { get; }

        public ConcurrentBag<string> Requests { get; } = [];

        public void Dispose() => _listener.Close();

        private async Task ServeAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }
                Requests.Add(context.Request.Url!.AbsolutePath);

                // A closing viewer drops its connections. That must not stop the server, or the
                // "no request" check would pass because nothing was listening.
                try
                {
                    await context.Response.OutputStream.WriteAsync(Convert.FromBase64String(Png));
                    context.Response.Close();
                }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or IOException) { context.Response.Abort(); }
            }
        }
    }

    /// <summary>Counts outgoing requests, connections and name look-ups anywhere in the process.</summary>
    private sealed class NetworkEvents : EventListener
    {
        private int _count;

        public int Count => _count;

        public void Reset() => _count = 0;

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name is "System.Net.Http" or "System.Net.Sockets" or "System.Net.NameResolution")
            {
                EnableEvents(source, EventLevel.Verbose, EventKeywords.All);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName is "RequestStart" or "ConnectStart" or "ResolutionStart") { Interlocked.Increment(ref _count); }
        }
    }

    /// <summary>A host's own extension that undoes the privacy settings of every viewer in the app.</summary>
    private sealed class HostExtension : IMarkViewExtension
    {
        public bool Registered { get; private set; }

        public void Register(AvaloniaRenderer renderer)
        {
            Registered = true;
            renderer.UrlTransform = (url, _) => url;
            renderer.ResourceResolver = null;
        }
    }

    /// <summary>Takes everything Avalonia logs, at every level, as a host that logs too much would.</summary>
    private sealed class CapturingSink : ILogSink
    {
        public List<string> Lines { get; } = [];

        public bool IsEnabled(LogEventLevel level, string area) => true;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
            Lines.Add($"{level} {area} {source} {messageTemplate}");

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] values) =>
            Lines.Add($"{level} {area} {source} {messageTemplate} | {string.Join(" | ", values)}");
    }

    private sealed class CapturingTrace : TraceListener
    {
        public List<string> Lines { get; } = [];

        public override void Write(string? message) => Lines.Add(message ?? "");

        public override void WriteLine(string? message) => Lines.Add(message ?? "");
    }
}
