using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;

using AwesomeAssertions;

using CDS.ScriptChat.Core;
using CDS.ScriptChat.Core.Tests;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>
/// Everything stays readable in every theme, judged from the pixels drawn rather than from the
/// brushes asked for.
/// </summary>
[TestClass]
public sealed class ThemeTests
{
    /// <summary>What WCAG asks of normal text at level AA.</summary>
    private const double MinContrast = 4.5;

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task Conversation_InEveryTheme_IsReadable(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, async () =>
    {
        using var harness = await ShowConversationAsync();

        AssertReadable(harness, dark);
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task ThemeSwitchedWhileOpen_Always_StaysReadable(bool fluent2, bool dark) => Ui.RunAsync(fluent2, !dark, async () =>
    {
        using var harness = await ShowConversationAsync();

        Application.Current!.RequestedThemeVariant = dark
            ? global::Avalonia.Styling.ThemeVariant.Dark
            : global::Avalonia.Styling.ThemeVariant.Light;
        Ui.Settle();

        AssertReadable(harness, dark);
    });

    [TestMethod]
    [DynamicData(nameof(Ui.Themes), typeof(Ui))]
    public Task HostPanelAndSettings_InEveryTheme_AreReadableAndFit(bool fluent2, bool dark) => Ui.RunAsync(fluent2, dark, () =>
    {
        using var panel = new ScriptChatHostPanel();
        var window = Ui.Show(panel);
        panel.SetTargets(HostPanelTests.MakeTarget("Processing"), HostPanelTests.MakeTarget("Workspace"));
        panel.UseStoredKey(new SessionApiKeyStore(), () => null, _ => { });
        panel.ApiKeyStore!.Save(ScriptChatProvider.Claude, "a-key");
        var settings = HostPanelTests.OpenSettings(window, panel);
        settings.Click(settings.Find<Button>("_applyButton"));

        AssertLegible(window, dark, panel.Find<ComboBox>("_targetSelector"), panel.Find<Button>("_newConversationButton"), panel.Find<Button>("_settingsButton"));
        AssertLegible(
            settings,
            dark,
            settings.Find<ComboBox>("_providerComboBox"),
            settings.Find<ComboBox>("_modelComboBox"),
            settings.Find<TextBox>("_apiKeyTextBox"),
            settings.Find<TextBlock>("_temporaryKeyNote"),
            settings.Find<TextBlock>("_statusText"),
            settings.Find<Button>("_testButton"),
            settings.Find<Button>("_forgetKeyButton"),
            settings.Find<Button>("_closeButton"));
        settings.Close();
        return Task.CompletedTask;
    });

    private static void AssertLegible(Window window, bool dark, params Control[] targets)
    {
        using var frame = window.CaptureRenderedFrame()!;
        foreach (var target in targets)
        {
            var (background, contrast) = Measure(frame, window, target);
            contrast.Should().BeGreaterThan(MinContrast, "{0} must be readable", target.Name);
            (Luminance(background) < 0.2).Should().Be(dark, "{0} should be on a {1} background", target.Name, dark ? "dark" : "light");

            var right = window.PointIn(target, target.Bounds.Width, 0).X;
            var bottom = window.PointIn(target, 0, target.Bounds.Height).Y;
            right.Should().BeLessThanOrEqualTo(window.ClientSize.Width, "{0} must not be cut off", target.Name);
            bottom.Should().BeLessThanOrEqualTo(window.ClientSize.Height, "{0} must not be cut off", target.Name);
        }
    }

    private static async Task<PanelHarness> ShowConversationAsync()
    {
        var harness = PanelHarness.With(
            [FakeChatClient.Text(SampleReplies.Code), FakeChatClient.Text(SampleReplies.Lists), .. PanelHarness.ProposeEdit()]);
        harness.Window.Height = 1700;
        await harness.AskAsync("one");
        await harness.AskAsync("two");
        await harness.AskAsync("three");
        return harness;
    }

    private static void AssertReadable(PanelHarness harness, bool dark)
    {
        using var frame = harness.Window.CaptureRenderedFrame()!;
        var diff = harness.Panel.All<DiffView>().Single();
        var stripes = diff.All<Border>().Where(b => b.Classes.Contains("stripe")).ToList();

        var checks = new (string What, Visual Target)[]
        {
            ("caption", harness.Entries[0].Find<SelectableTextBlock>("_caption")),
            ("prose", harness.Panel.All<TextBlock>().First(t => t.Classes.Contains("markdown-paragraph"))),
            ("code", harness.Panel.All<Border>().First(b => b.Classes.Contains("markdown-code-block"))),
            ("removed line", stripes[0]),
            ("added line", stripes[1]),
            ("unchanged line", stripes[2]),
            ("status", harness.Panel.Find<TextBlock>("_statusText")),
        };

        foreach (var (what, target) in checks)
        {
            var (background, contrast) = Measure(frame, harness.Window, target);
            contrast.Should().BeGreaterThan(MinContrast, "{0} must be readable", what);
            (Luminance(background) < 0.2).Should().Be(dark, "{0} should be on a {1} background", what, dark ? "dark" : "light");
        }

        Measure(frame, harness.Window, stripes[0]).Background.Should().NotBe(Measure(frame, harness.Window, stripes[1]).Background);
    }

    /// <summary>The commonest colour in an area, and the best contrast anything in it has with that.</summary>
    private static (Color Background, double Contrast) Measure(Bitmap frame, Window window, Visual target)
    {
        var topLeft = window.PointIn(target, 0, 0);
        var area = new PixelRect((int)topLeft.X + 2, (int)topLeft.Y + 1, (int)target.Bounds.Width - 4, (int)target.Bounds.Height - 2);
        var pixels = new uint[area.Width * area.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(area, handle.AddrOfPinnedObject(), pixels.Length * sizeof(uint), area.Width * sizeof(uint));
        }
        finally
        {
            handle.Free();
        }

        var redFirst = frame.Format == global::Avalonia.Platform.PixelFormat.Rgba8888;
        var background = ToColour(pixels.GroupBy(p => p).MaxBy(g => g.Count())!.Key, redFirst);
        var contrast = pixels.Distinct().Max(p => Contrast(ToColour(p, redFirst), background));
        return (background, contrast);
    }

    private static Color ToColour(uint pixel, bool redFirst)
    {
        var colour = Color.FromUInt32(pixel);
        return redFirst ? Color.FromArgb(colour.A, colour.B, colour.G, colour.R) : colour;
    }

    private static double Contrast(Color a, Color b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(Color colour)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(colour.R)) + (0.7152 * Channel(colour.G)) + (0.0722 * Channel(colour.B));
    }
}
