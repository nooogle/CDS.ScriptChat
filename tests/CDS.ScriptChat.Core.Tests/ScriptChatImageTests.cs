using AwesomeAssertions;

namespace CDS.ScriptChat.Core.Tests;

[TestClass]
[TestCategory("Images")]
public sealed class ScriptChatImageTests
{
    private static IEnumerable<object[]> SupportedImages =>
    [
        [TestImages.Png(), "image/png"],
        [TestImages.Jpeg(), "image/jpeg"],
        [TestImages.Gif(), "image/gif"],
        [TestImages.WebP(), "image/webp"],
    ];

    [TestMethod]
    [DynamicData(nameof(SupportedImages))]
    public void Constructor_SupportedType_KeepsTheBytesAndType(byte[] data, string mediaType)
    {
        var image = new ScriptChatImage(data, mediaType);

        image.Data.ToArray().Should().Equal(data);
        image.MediaType.Should().Be(mediaType);
    }

    [TestMethod]
    [DataRow("IMAGE/JPEG")]
    [DataRow("image/jpg")]
    public void Constructor_OtherSpellingOfAType_IsNormalised(string mediaType)
    {
        new ScriptChatImage(TestImages.Jpeg(), mediaType).MediaType.Should().Be("image/jpeg");
    }

    [TestMethod]
    public void Constructor_BytesChangedAfterwards_AreNotSharedWithTheImage()
    {
        var data = TestImages.Png();
        var image = new ScriptChatImage(data, "image/png");

        data[20] = 99;

        image.Data.Span[20].Should().Be(0, "what has been sent must never change (D38)");
    }

    [TestMethod]
    public void Constructor_UnsupportedType_Throws()
    {
        var act = () => new ScriptChatImage(TestImages.Bmp(), "image/bmp");

        act.Should().Throw<ArgumentException>().WithMessage("*PNG, JPEG, GIF and WebP*");
    }

    [TestMethod]
    public void Constructor_BytesAreAnotherType_Throws()
    {
        var act = () => new ScriptChatImage(TestImages.Jpeg(), "image/png");

        act.Should().Throw<ArgumentException>().WithMessage("*does not match*");
    }

    [TestMethod]
    public void Constructor_NoBytes_Throws()
    {
        var act = () => new ScriptChatImage(ReadOnlyMemory<byte>.Empty, "image/png");

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Constructor_AtTheSizeLimit_IsAcceptedAndOneByteMoreIsNot()
    {
        var limit = ScriptChatImageLimits.MaxBytesPerImage;
        var tooLarge = () => TestImages.PngImage(limit + 1);

        TestImages.PngImage(limit).Data.Length.Should().Be(limit);
        tooLarge.Should().Throw<ArgumentException>().WithMessage("*7.5 MB*");
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("  ", null)]
    [DataRow(" Slot 1, at half size\n", "Slot 1, at half size")]
    public void Description_IsTrimmed_AndNullWhenBlank(string? given, string? expected)
    {
        new ScriptChatImage(TestImages.Png(), "image/png") { Description = given }.Description.Should().Be(expected);
    }

    [TestMethod]
    public void ToString_GivesOnlyTheTypeName()
    {
        new ScriptChatImage(TestImages.Png(), "image/png") { Description = "Secret" }.ToString().Should().Be(typeof(ScriptChatImage).FullName);
    }
}
