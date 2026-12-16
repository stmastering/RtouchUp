using HumanPro.AI;
using Xunit;

namespace HumanPro.Imaging.Tests;

/// <summary>
/// Real ONNX smoke test. Enabled in CI with HUMANPRO_MODEL_SMOKE=1 so ordinary
/// local test runs do not unexpectedly download model weights.
/// </summary>
public sealed class OnnxModelSmokeTests
{
    [Fact]
    public async Task PinnedModels_LoadAndRunCpuInference()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("HUMANPRO_MODEL_SMOKE"), "1", StringComparison.Ordinal))
            return;

        var manager = new ModelManager();
        foreach (var model in new[] { ModelManager.UltraFaceRfb320, ModelManager.FaceParsingBiSeNet })
        {
            if (!await manager.IsInstalledAsync(model))
                await manager.InstallAsync(model);
            Assert.True(await manager.IsInstalledAsync(model));
        }

        const int width = 256;
        const int height = 256;
        var rgb = new byte[width * height * 3];
        var random = new Random(1729);
        random.NextBytes(rgb);

        using var detector = new FaceDetectionSession(
            manager.GetModelPath(ModelManager.UltraFaceRfb320), preferDirectMl: false);
        var detections = detector.Detect(rgb, width, height, confidenceThreshold: 0.99f);
        Assert.NotNull(detections);

        using var parser = new FaceParsingSession(
            manager.GetModelPath(ModelManager.FaceParsingBiSeNet), preferDirectMl: false);
        var mask = parser.CreateSkinMask(rgb, width, height,
            new[] { new FaceRegion(32, 32, 192, 192) });

        Assert.Equal(width * height, mask.Length);
        Assert.All(mask, value => Assert.True(value is 0 or 255));
    }
}
