using HumanPro.AI;
using Xunit;

namespace HumanPro.Imaging.Tests;

public sealed class FaceRegionTests
{
    [Fact]
    public void Validate_AcceptsRectangleAtImageOrigin()
    {
        var face = new FaceRegion(0, 0, 40, 60);
        Assert.Equal(face, face.Validate(100, 100));
    }

    [Fact]
    public void Validate_AcceptsRectangleTouchingBottomRightEdge()
    {
        var face = new FaceRegion(60, 40, 40, 60);
        Assert.Equal(face, face.Validate(100, 100));
    }

    [Theory]
    [InlineData(-1, 0, 10, 10)]
    [InlineData(0, -1, 10, 10)]
    [InlineData(0, 0, 0, 10)]
    [InlineData(0, 0, 10, 0)]
    [InlineData(91, 0, 10, 10)]
    [InlineData(0, 91, 10, 10)]
    public void Validate_RejectsInvalidOrOutOfBoundsRectangle(int x, int y, int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FaceRegion(x, y, width, height).Validate(100, 100));
    }

    [Fact]
    public void Validate_RejectsInvalidImageDimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaceRegion(0, 0, 1, 1).Validate(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaceRegion(0, 0, 1, 1).Validate(10, -1));
    }

    [Fact]
    public void Validate_UsesOverflowSafeBoundsChecks()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FaceRegion(int.MaxValue, 0, int.MaxValue, 1).Validate(100, 100));
    }
}
