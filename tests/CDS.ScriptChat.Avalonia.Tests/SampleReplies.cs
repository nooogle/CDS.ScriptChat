namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>Replies of the kinds a model really gives.</summary>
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

        See the [OpenCV documentation](https://docs.opencv.org/4.x/) for more.
        """;

    public const string Table = """
        The thresholds compared:

        | Method | Speed | Lighting | Parameters | Best for |
        |:--|--:|:-:|---|---|
        | `Threshold` | 0.4 ms | Uniform only | threshold | Backlit parts |
        | `AdaptiveThreshold` | 3.1 ms | Uneven | blockSize, c | Documentation, labels |
        | `InRange` | 0.9 ms | Uniform colour | lower, upper | Colour segmentation |
        """;

    public const string Lists = """
        ### What to try next

        1. Raise the **lower** Canny threshold.
           - Start at `50`
        2. Fit lines again.

        - [x] Convert to grey
        - [ ] Tune the threshold

        > Thin lines vanish first, so check them at every step.
        """;

    /// <summary>A reply several times the height of the transcript.</summary>
    public static string Tall { get; } = string.Join("\n\n", Enumerable.Range(1, 60).Select(i => $"Paragraph {i}."));
}
