using HumanPro.Masks;
using HumanPro.Retouch;
using Xunit;

namespace HumanPro.Imaging.Tests;

public sealed class MaskBufferTests
{
    [Fact]
    public void AcceptsExactMaskDimensions()
    {
        var mask = new MaskBuffer(2, 2, [0, 64, 128, 255]);
        Assert.Equal(2, mask.Width);
        Assert.Equal(2, mask.Height);
        Assert.Equal(4, mask.Values.Length);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    [InlineData(-1, 2)]
    public void RejectsInvalidDimensions(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new MaskBuffer(width, height, []));

    [Fact]
    public void ReportsInvalidHeightParameter()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new MaskBuffer(1, 0, []));
        Assert.Equal("height", exception.ParamName);
    }

    [Fact]
    public void RetainsTheSuppliedBackingArray()
    {
        byte[] values = [10, 20, 30, 40];
        var mask = new MaskBuffer(2, 2, values);
        Assert.Same(values, mask.Values);
    }

    [Fact]
    public void RejectsNullValues() =>
        Assert.Throws<ArgumentNullException>(() => new MaskBuffer(1, 1, null!));

    [Fact]
    public void RejectsWrongMaskLength() =>
        Assert.Throws<ArgumentException>(() => new MaskBuffer(2, 2, new byte[3]));

    [Fact]
    public void RejectsDimensionsWhoseAreaOverflows() =>
        Assert.Throws<OverflowException>(() => new MaskBuffer(int.MaxValue, 2, []));
}

public sealed class RetouchSettingsTests
{
    [Fact]
    public void AcceptsDefaultSettings()
    {
        var settings = new RetouchSettings();
        Assert.Same(settings, settings.Validate());
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsOutOfRangeOrNonFiniteStrength(double strength) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetouchSettings(CleanupStrength: strength).Validate());

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void AcceptsBoundaryStrengthsForEverySetting(double strength) =>
        Assert.Equal(new RetouchSettings(strength, strength, strength), new RetouchSettings(strength, strength, strength).Validate());

    [Fact]
    public void ValidatesSmoothingAndAiStrengthIndependently()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetouchSettings(SmoothingStrength: 1.1).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetouchSettings(AiStrength: double.NaN).Validate());
    }
}


public sealed class NativeSkinSmoothingTests
{
    [Fact]
    public void SmoothsOnlyPixelsSelectedByMaskAndPreservesAlpha()
    {
        const int width = 5, height = 5, stride = width * 4;
        var pixels = new byte[stride * height];
        for (var i = 0; i < width * height; i++)
        {
            pixels[i * 4] = 100;
            pixels[i * 4 + 1] = 100;
            pixels[i * 4 + 2] = 100;
            pixels[i * 4 + 3] = 255;
        }

        var center = (2 * width + 2) * 4;
        pixels[center] = pixels[center + 1] = pixels[center + 2] = 120;
        var maskValues = new byte[width * height];
        maskValues[2 * width + 2] = 255;

        var request = new HumanPro.Application.ImageProcessingRequest(
            new HumanPro.Imaging.PixelBuffer(width, height, stride, pixels),
            new RetouchSettings(SmoothingStrength: 1),
            new MaskBuffer(width, height, maskValues));
        var result = new HumanPro.NativeAPI.NativeImageProcessor().Process(request);

        Assert.InRange(result.Pixels[center], 100, 119);
        Assert.Equal(100, result.Pixels[0]);
        Assert.Equal(255, result.Pixels[center + 3]);
    }

    [Fact]
    public void RejectsSmoothingWithoutExplicitMask()
    {
        var request = new HumanPro.Application.ImageProcessingRequest(
            new HumanPro.Imaging.PixelBuffer(1, 1, 4, [100, 100, 100, 255]),
            new RetouchSettings(SmoothingStrength: 0.5));

        Assert.Throws<InvalidOperationException>(
            () => new HumanPro.NativeAPI.NativeImageProcessor().Process(request));
    }
}
