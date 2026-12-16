using HumanPro.AI;
using Microsoft.ML.OnnxRuntime.Tensors;
using Xunit;

namespace HumanPro.Imaging.Tests;

public sealed class UltraFacePostprocessorTests
{
    [Fact]
    public void Letterbox_PreservesPortraitAspectRatioAndCentersHorizontalPadding()
    {
        var transform = UltraFacePreprocessor.GetTransform(480, 640);
        Assert.Equal(0.375f, transform.Scale, 5);
        Assert.Equal(70, transform.PadX);
        Assert.Equal(0, transform.PadY);
        Assert.Equal(180, transform.ResizedWidth);
        Assert.Equal(240, transform.ResizedHeight);
    }

    [Fact]
    public void Decode_MapsLetterboxedBoxBackToOriginalPortraitCoordinates()
    {
        var transform = UltraFacePreprocessor.GetTransform(480, 640);
        var scores = new DenseTensor<float>(new[] { 1, 1, 2 });
        scores[0, 0, 1] = 0.95f;
        var boxes = new DenseTensor<float>(new[] { 1, 1, 4 });
        // A 120x160 source rectangle at (120,160) becomes this normalized model box.
        boxes[0, 0, 0] = 115f / 320f;
        boxes[0, 0, 1] = 60f / 240f;
        boxes[0, 0, 2] = 160f / 320f;
        boxes[0, 0, 3] = 120f / 240f;

        var faces = UltraFacePostprocessor.Decode(scores, boxes, 480, 640, 0.7f, 0.3f, transform);

        var face = Assert.Single(faces);
        Assert.Equal(new FaceRegion(120, 160, 120, 160), face.Region);
        Assert.Equal(0.95f, face.Confidence, 5);
    }

    [Fact]
    public void Decode_FiltersLowConfidenceAndSuppressesDuplicateBoxes()
    {
        var transform = UltraFacePreprocessor.GetTransform(320, 240);
        var scores = new DenseTensor<float>(new[] { 1, 3, 2 });
        scores[0, 0, 1] = 0.91f;
        scores[0, 1, 1] = 0.84f;
        scores[0, 2, 1] = 0.2f;
        var boxes = new DenseTensor<float>(new[] { 1, 3, 4 });
        for (var i = 0; i < 2; i++)
        {
            boxes[0, i, 0] = 0.2f;
            boxes[0, i, 1] = 0.2f;
            boxes[0, i, 2] = 0.6f;
            boxes[0, i, 3] = 0.8f;
        }
        boxes[0, 2, 0] = 0.7f;
        boxes[0, 2, 1] = 0.7f;
        boxes[0, 2, 2] = 0.9f;
        boxes[0, 2, 3] = 0.9f;

        var faces = UltraFacePostprocessor.Decode(scores, boxes, 320, 240, 0.7f, 0.3f, transform);

        var face = Assert.Single(faces);
        Assert.Equal(0.91f, face.Confidence, 5);
    }
}
