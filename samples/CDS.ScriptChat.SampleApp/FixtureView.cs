using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace CDS.ScriptChat.SampleApp;

/// <summary>
/// Draws the parts on the fixture, each at its measured size, with any that is out of tolerance in
/// red. It stands in for the camera image a real station would show.
/// </summary>
/// <remarks>Nothing to do with the chat, except that <see cref="ToPng"/> gives it something to attach.</remarks>
[DesignerCategory("Code")]
internal sealed class FixtureView : Control
{
    private const float PixelsPerMillimetre = 5;

    private static readonly Color s_background = Color.FromArgb(38, 42, 48);
    private static readonly Color s_good = Color.FromArgb(96, 170, 110);
    private static readonly Color s_bad = Color.FromArgb(214, 92, 80);
    private static readonly Size s_pictureSize = new(600, 130);

    private readonly ScriptGlobals _job = new() { API = new InspectionApi(_ => { }) };

    /// <summary>Initialises a new instance of the <see cref="FixtureView"/> class.</summary>
    public FixtureView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    /// <summary>Gives the picture as the bytes of a PNG file.</summary>
    /// <returns>The encoded picture.</returns>
    public byte[] ToPng()
    {
        // At twice the size, so that the labels are easy for a model to read.
        const int Scale = 2;
        using var bitmap = new Bitmap(s_pictureSize.Width * Scale, s_pictureSize.Height * Scale);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            Draw(graphics, s_pictureSize, Scale);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    /// <inheritdoc />
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var scale = DeviceDpi / 96F;
        Draw(e.Graphics, new SizeF(ClientSize.Width / scale, ClientSize.Height / scale), scale);
    }

    private void Draw(Graphics graphics, SizeF size, float scale)
    {
        graphics.Clear(s_background);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.ScaleTransform(scale, scale);

        using var good = new SolidBrush(s_good);
        using var bad = new SolidBrush(s_bad);
        using var font = new Font("Segoe UI", 12, GraphicsUnit.Pixel);
        using var centred = new StringFormat { Alignment = StringAlignment.Center };

        var width = size.Width / _job.API.Parts.Count;
        for (var i = 0; i < _job.API.Parts.Count; i++)
        {
            var part = _job.API.Parts[i];
            var reading = _job.API.Measure(part);
            var isGood = reading >= _job.LowerLimitMm && reading <= _job.UpperLimitMm;
            var centre = new PointF((i + 0.5F) * width, (size.Height / 2) - 12);
            var diameter = (float)reading * PixelsPerMillimetre;

            graphics.FillEllipse(isGood ? good : bad, centre.X - (diameter / 2), centre.Y - (diameter / 2), diameter, diameter);

            var label = string.Create(CultureInfo.InvariantCulture, $"{part}  {reading:0.00} mm");
            graphics.DrawString(label, font, Brushes.White, centre.X, size.Height - 24, centred);
        }
    }
}
