using CDS.ScriptChat.Core;

namespace AvaloniaMarkdownTrial;

/// <summary>One transcript item: a caption, then prose, then a diff if an edit was proposed.</summary>
internal sealed record Turn(string Caption, string? Markdown, IReadOnlyList<ScriptDiffLine>? Diff = null);

internal static class SampleReplies
{
    public const string Code = """
        Your blur is too strong for thin lines. Use a `GaussianBlur` with a **3×3** kernel, then Canny. A `List<int>` works, and so does a List<int> written outside backticks.

        ```csharp
        using var grey = new Mat();
        Cv2.CvtColor(Source, grey, ColorConversionCodes.BGR2GRAY);

        // A deliberately long line, well past the width of a docked chat panel:
        Cv2.AdaptiveThreshold(grey, grey, maxValue: 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.BinaryInv, blockSize: 31, c: 7);

        foreach (var contour in contours.Where(c => Cv2.ContourArea(c) > 50))
        {
            Console.WriteLine($"{contour.Length} points");
        }
        ```

        See the [OpenCV documentation](https://docs.opencv.org/4.x/) or https://example.com/a/very/long/path/that/has/no/spaces/in/it/at/all/index.html.
        """;

    public const string Lists = """
        ### What to try next

        1. Raise the **lower** Canny threshold.
           - Start at `50`
           - Then try `80`, watching the *faint* lines
        2. Close small gaps:
           ```csharp
           Cv2.MorphologyEx(edges, edges, MorphTypes.Close, kernel);
           ```
        3. Fit lines again.

        - [x] Convert to grey
        - [ ] Tune the threshold

        > Thin lines vanish first, so check them at every step.
        """;

    /// <summary>The table from the WinForms test host, which shows issue #42.</summary>
    public const string Table = """
        For faint, thin, *straight* lines you generally need two stages: enhance the evidence, then fit lines.

        | API | Notes |
        |---|---|
        | `Cv2.HoughLines(img, rho, theta, threshold, srn, stn)` | Accumulates along the whole line — the most sensitive option for long faint lines. |
        | `Cv2.HoughLinesP(img, rho, theta, threshold, minLineLength, maxLineGap)` | Gives endpoints; `maxLineGap` bridges dropouts in a broken faint line. |

        And the thresholds compared:

        | Method | Speed | Lighting | Parameters | Best for |
        |:--|--:|:-:|---|---|
        | `Threshold` | 0.4 ms | Uniform only | threshold | Backlit parts |
        | `AdaptiveThreshold` | 3.1 ms | Uneven | blockSize, c | Documentation, labels |
        | `InRange` | 0.9 ms | Uniform colour | lower, upper | Colour segmentation |
        """;

    private const string Before = """
        using var grey = Source.CvtColor(ColorConversionCodes.BGR2GRAY);
        Cv2.GaussianBlur(grey, grey, new Size(9, 9), 0);
        Cv2.Canny(grey, edges, 100, 200);
        Show(edges);
        """;

    private const string After = """
        using var grey = Source.CvtColor(ColorConversionCodes.BGR2GRAY);
        Cv2.GaussianBlur(grey, grey, new Size(3, 3), 0);
        Cv2.Canny(grey, edges, threshold1: 50, threshold2: 150, apertureSize: 3, L2gradient: true);
        Show(edges);
        """;

    public static IReadOnlyList<Turn> Conversation { get; } =
    [
        new("You", "Why are my thin lines disappearing?"),
        new("Assistant", Code),
        new("You", "Can you fix it?"),
        new("Assistant · proposed an edit — smaller blur, lower thresholds",
            "This keeps the thin lines. Only the blur and `Canny` calls change.", ScriptDiff.Compute(Before, After)),
        new("You", "Compare the detectors."),
        new("Assistant", Table),
        new("You", "What next?"),
        new("Assistant", Lists),
    ];

    public static IReadOnlyList<Turn> Long(int turns) =>
        [.. Enumerable.Range(0, turns).Select(i => Conversation[i % Conversation.Count] with
        {
            Caption = $"{i + 1}. {Conversation[i % Conversation.Count].Caption}",
        })];
}
