using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace CDS.ScriptChat.SampleApp;

/// <summary>
/// Draws the parts on the fixture, each at its measured size, with one that is out of tolerance in
/// red. It stands in for the camera image a real station would show.
/// </summary>
/// <remarks>Nothing to do with the chat, except that <see cref="ToPng"/> gives it something to attach.</remarks>
internal sealed class FixtureView : Control
{
    private const double PixelsPerMillimetre = 5;

    private static readonly IBrush s_background = new SolidColorBrush(Color.FromRgb(38, 42, 48));
    private static readonly IBrush s_good = new SolidColorBrush(Color.FromRgb(96, 170, 110));
    private static readonly IBrush s_bad = new SolidColorBrush(Color.FromRgb(214, 92, 80));

    private readonly ScriptGlobals _job = new() { API = new InspectionApi(_ => { }) };

    /// <summary>Gives the picture as the bytes of a PNG file.</summary>
    /// <returns>The encoded picture.</returns>
    public byte[] ToPng()
    {
        // At twice the size, so that the labels are easy for a model to read.
        using var bitmap = new RenderTargetBitmap(
            new PixelSize((int)(Bounds.Width * 2), (int)(Bounds.Height * 2)),
            new Vector(192, 192));

        using (var context = bitmap.CreateDrawingContext())
        {
            Draw(context);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context) => Draw(context);

    private void Draw(DrawingContext context)
    {
        context.FillRectangle(s_background, new Rect(Bounds.Size));

        var width = Bounds.Width / _job.API.Parts.Count;
        for (var i = 0; i < _job.API.Parts.Count; i++)
        {
            var part = _job.API.Parts[i];
            var reading = _job.API.Measure(part);
            var isGood = reading >= _job.LowerLimitMm && reading <= _job.UpperLimitMm;
            var centre = new Point((i + 0.5) * width, Bounds.Height / 2 - 12);
            var radius = reading * PixelsPerMillimetre / 2;

            context.DrawEllipse(isGood ? s_good : s_bad, null, centre, radius, radius);

            var label = new FormattedText(
                string.Create(CultureInfo.InvariantCulture, $"{part}  {reading:0.00} mm"),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                12,
                Brushes.White);
            context.DrawText(label, new Point(centre.X - (label.Width / 2), Bounds.Height - 24));
        }
    }
}
