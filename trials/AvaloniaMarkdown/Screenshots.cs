using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;

namespace AvaloniaMarkdownTrial;

internal static class Screenshots
{
    public static async Task<int> RunAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var fluent2 in new[] { false, true })
        {
            // Opened light, then switched to dark while showing. The theme family is set before the
            // window opens: Avalonia leaves a window's old background when the family changes under it.
            TrialApp.UseFluent2(fluent2);
            Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
            var window = Open(new TranscriptView(SampleReplies.Conversation, virtualise: false), 380, 2000);
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                Application.Current!.RequestedThemeVariant = variant;
                await SettleAsync();
                Save(window, folder, $"transcript-{(fluent2 ? "fluent2" : "fluent")}-{variant.Key}".ToLowerInvariant());
            }

            window.Close();
        }

        TrialApp.UseFluent2(false);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        foreach (var wide in new[] { false, true })
        {
            var viewer = SafeMarkdown.Create(_ => { }, wide);
            viewer.Markdown = SampleReplies.Table;
            var themed = new UserControl { Content = viewer, Padding = new Thickness(10) };
            themed.Styles.AddRange(TrialApp.MarkdownStyles());
            var window = Open(themed, 380, 620);
            await SettleAsync();
            Save(window, folder, wide ? "table-ours" : "table-markview-default");
            window.Close();
        }

        return 0;
    }

    public static Window Open(Control content, double width, double height)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        return window;
    }

    public static async Task SettleAsync()
    {
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.Delay(30);
        }
    }

    public static void Save(Window window, string folder, string name)
    {
        using var frame = window.CaptureRenderedFrame();
        frame!.Save(Path.Combine(folder, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
}
