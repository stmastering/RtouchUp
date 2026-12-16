using HumanPro.Application;
using HumanPro.Imaging;
using HumanPro.Masks;
using HumanPro.Retouch;
using Xunit;

namespace HumanPro.Imaging.Tests;

public sealed class ImageProcessingRequestTests
{
    private static PixelBuffer Source() => new(2, 2, 8, new byte[16]);

    [Fact]
    public void UsesDefaultSettingsWhenNoneAreProvided()
    {
        var request = new ImageProcessingRequest(Source());
        Assert.Equal(new RetouchSettings(), request.Settings);
        Assert.Null(request.Mask);
    }

    [Fact]
    public void RetainsSourceSettingsAndMask()
    {
        var source = Source();
        var settings = new RetouchSettings(CleanupStrength: 0.5);
        var mask = new MaskBuffer(2, 2, [0, 64, 128, 255]);
        var request = new ImageProcessingRequest(source, settings, mask);

        Assert.Same(source, request.Source);
        Assert.Same(settings, request.Settings);
        Assert.Same(mask, request.Mask);
    }

    [Fact]
    public void RejectsMaskWithMismatchedDimensions()
    {
        var mask = new MaskBuffer(1, 1, [255]);
        Assert.Throws<ArgumentException>(() => new ImageProcessingRequest(Source(), mask: mask));
    }

    [Fact]
    public void RejectsInvalidSettings()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ImageProcessingRequest(Source(), new RetouchSettings(AiStrength: double.NaN)));
    }

    [Fact]
    public void RejectsNullSource()
    {
        Assert.Throws<ArgumentNullException>(() => new ImageProcessingRequest(null!));
    }
}
