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
    public void RejectsWrongMaskLength() =>
        Assert.Throws<ArgumentException>(() => new MaskBuffer(2, 2, new byte[3]));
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
    public void RejectsOutOfRangeOrNonFiniteStrength(double strength) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetouchSettings(CleanupStrength: strength).Validate());

    [Fact]
    public void AcceptsBoundaryStrengths() =>
        Assert.Equal(1, new RetouchSettings(1, 0, 1).Validate().CleanupStrength);
}
