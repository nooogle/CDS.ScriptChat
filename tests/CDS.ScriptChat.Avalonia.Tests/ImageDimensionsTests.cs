using Avalonia.Media.Imaging;

using AwesomeAssertions;

namespace CDS.ScriptChat.Avalonia.Tests;

/// <summary>The size is read from the header, so that a huge picture is never decoded.</summary>
[TestClass]
[TestCategory("Images")]
public sealed class ImageDimensionsTests
{
    [TestMethod]
    public Task RealPngAndJpeg_AreMeasured() => Ui.RunAsync(() =>
    {
        ImageDimensions.CountPixels(Pictures.Png(300, 200)).Should().Be(60_000);
        ImageDimensions.CountPixels(Pictures.Jpeg(300, 200)).Should().Be(60_000);
        return Task.CompletedTask;
    });

    // The start of a file of each kind, 300 by 200, laid out as its specification says.
    [TestMethod]
    [DataRow("474946383961" + "2C01" + "C800", DisplayName = "GIF")]
    [DataRow("52494646000000005745425056503820" + "00000000" + "000000" + "9D012A" + "2C01" + "C800", DisplayName = "WebP, lossy")]
    [DataRow("5249464600000000574542505650384C" + "00000000" + "2F" + "2BC13100", DisplayName = "WebP, lossless")]
    [DataRow("52494646000000005745425056503858" + "00000000" + "00000000" + "2B0100" + "C70000", DisplayName = "WebP, extended")]
    [DataRow("FFD8" + "FFE00004AAAA" + "FF" + "FFC2000B08" + "00C8" + "012C", DisplayName = "JPEG, progressive, with padding")]
    public void Header_IsMeasured(string hex) =>
        ImageDimensions.CountPixels(Convert.FromHexString(hex)).Should().Be(60_000);

    [TestMethod]
    [DataRow("89504E470D0A1A0A", DisplayName = "PNG cut short")]
    [DataRow("FFD8FFE00004AAAA", DisplayName = "JPEG cut short")]
    [DataRow("FFD8FFE00004AAAA0000", DisplayName = "JPEG with no marker where one belongs")]
    [DataRow("5249464600000000574542505858585800000000", DisplayName = "WebP of an unknown kind")]
    public void UnreadableHeader_IsNotMeasured(string hex) =>
        ImageDimensions.CountPixels(Convert.FromHexString(hex)).Should().BeNull();
}
