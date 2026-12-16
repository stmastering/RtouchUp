using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace HumanPro.AI;

/// <summary>A face rectangle and detector confidence in source-image coordinates.</summary>
public readonly record struct FaceDetection(FaceRegion Region, float Confidence);

/// <summary>
/// UltraFace RFB-320 inference. Input is packed RGB24; output rectangles are mapped
/// from the letterboxed 320x240 tensor back to the original image.
/// </summary>
public sealed class FaceDetectionSession : IDisposable
{
    public const int ModelWidth = 320;
    public const int ModelHeight = 240;
    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly string _scoresName;
    private readonly string _boxesName;

    public FaceDetectionSession(string modelPath, bool preferDirectMl = true)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("Face detection model is not installed.", modelPath);

        SessionOptions? options = null;
        try
        {
            options = new SessionOptions();
            if (preferDirectMl) options.AppendExecutionProvider_DML();
            _session = new InferenceSession(modelPath, options);
        }
        catch when (preferDirectMl)
        {
            options?.Dispose();
            options = new SessionOptions();
            _session = new InferenceSession(modelPath, options);
        }
        finally { options?.Dispose(); }

        _inputName = _session.InputMetadata.Keys.Single();
        var outputs = _session.OutputMetadata.Keys.ToArray();
        if (outputs.Length != 2)
            throw new InvalidDataException("UltraFace model must expose confidence and box outputs.");
        _scoresName = outputs[0];
        _boxesName = outputs[1];
    }

    public IReadOnlyList<FaceDetection> Detect(ReadOnlySpan<byte> rgb, int width, int height,
        float confidenceThreshold = 0.7f, float iouThreshold = 0.3f)
    {
        if (width <= 0 || height <= 0 || rgb.Length != checked(width * height * 3))
            throw new ArgumentException("Expected tightly packed RGB24 image data.", nameof(rgb));
        if (!float.IsFinite(confidenceThreshold) || confidenceThreshold is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(confidenceThreshold));
        if (!float.IsFinite(iouThreshold) || iouThreshold is <= 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(iouThreshold));

        var input = UltraFacePreprocessor.CreateTensor(rgb, width, height);
        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, input) });
        var scores = results.Single(x => x.Name == _scoresName).AsTensor<float>();
        var boxes = results.Single(x => x.Name == _boxesName).AsTensor<float>();
        return UltraFacePostprocessor.Decode(scores, boxes, width, height,
            confidenceThreshold, iouThreshold, UltraFacePreprocessor.GetTransform(width, height));
    }

    public void Dispose() => _session.Dispose();
}

/// <summary>Aspect-preserving RGB letterbox and UltraFace input normalization.</summary>
internal static class UltraFacePreprocessor
{
    internal readonly record struct Transform(float Scale, int PadX, int PadY, int ResizedWidth, int ResizedHeight);

    internal static Transform GetTransform(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        var scale = Math.Min((float)FaceDetectionSession.ModelWidth / width,
            (float)FaceDetectionSession.ModelHeight / height);
        var rw = Math.Clamp((int)Math.Round(width * scale), 1, FaceDetectionSession.ModelWidth);
        var rh = Math.Clamp((int)Math.Round(height * scale), 1, FaceDetectionSession.ModelHeight);
        return new Transform(scale, (FaceDetectionSession.ModelWidth - rw) / 2,
            (FaceDetectionSession.ModelHeight - rh) / 2, rw, rh);
    }

    internal static DenseTensor<float> CreateTensor(ReadOnlySpan<byte> rgb, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgb.Length != checked(width * height * 3))
            throw new ArgumentException("Expected tightly packed RGB24 image data.", nameof(rgb));
        var transform = GetTransform(width, height);
        var tensor = new DenseTensor<float>(new[] { 1, 3, FaceDetectionSession.ModelHeight, FaceDetectionSession.ModelWidth });
        // Padding RGB=127 becomes zero after the model's (pixel - 127) / 128 normalization.
        for (var y = 0; y < FaceDetectionSession.ModelHeight; y++)
        for (var x = 0; x < FaceDetectionSession.ModelWidth; x++)
            for (var c = 0; c < 3; c++)
                tensor[0, c, y, x] = 0f;

        for (var y = 0; y < transform.ResizedHeight; y++)
        for (var x = 0; x < transform.ResizedWidth; x++)
        {
            var sx = Math.Clamp((int)((x + 0.5) * width / transform.ResizedWidth), 0, width - 1);
            var sy = Math.Clamp((int)((y + 0.5) * height / transform.ResizedHeight), 0, height - 1);
            var source = (sy * width + sx) * 3;
            var dx = x + transform.PadX;
            var dy = y + transform.PadY;
            for (var c = 0; c < 3; c++)
                tensor[0, c, dy, dx] = (rgb[source + c] - 127f) / 128f;
        }
        return tensor;
    }
}

internal static class UltraFacePostprocessor
{
    internal static IReadOnlyList<FaceDetection> Decode(Tensor<float> scores, Tensor<float> boxes,
        int imageWidth, int imageHeight, float confidenceThreshold, float iouThreshold,
        UltraFacePreprocessor.Transform transform)
    {
        if (scores.Dimensions.Length != 3 || boxes.Dimensions.Length != 3 ||
            scores.Dimensions[0] != 1 || boxes.Dimensions[0] != 1 ||
            scores.Dimensions[2] < 2 || boxes.Dimensions[2] != 4 ||
            scores.Dimensions[1] != boxes.Dimensions[1])
            throw new InvalidDataException("Unexpected UltraFace output tensor shapes.");

        var candidates = new List<FaceDetection>();
        var count = scores.Dimensions[1];
        for (var i = 0; i < count; i++)
        {
            var confidence = scores[0, i, 1];
            if (!float.IsFinite(confidence) || confidence < confidenceThreshold) continue;
            var x1 = (boxes[0, i, 0] * FaceDetectionSession.ModelWidth - transform.PadX) / transform.Scale;
            var y1 = (boxes[0, i, 1] * FaceDetectionSession.ModelHeight - transform.PadY) / transform.Scale;
            var x2 = (boxes[0, i, 2] * FaceDetectionSession.ModelWidth - transform.PadX) / transform.Scale;
            var y2 = (boxes[0, i, 3] * FaceDetectionSession.ModelHeight - transform.PadY) / transform.Scale;
            if (!float.IsFinite(x1 + y1 + x2 + y2)) continue;
            var left = Math.Clamp((int)Math.Floor(x1), 0, imageWidth);
            var top = Math.Clamp((int)Math.Floor(y1), 0, imageHeight);
            var right = Math.Clamp((int)Math.Ceiling(x2), 0, imageWidth);
            var bottom = Math.Clamp((int)Math.Ceiling(y2), 0, imageHeight);
            if (right <= left || bottom <= top) continue;
            candidates.Add(new FaceDetection(new FaceRegion(left, top, right - left, bottom - top), confidence));
        }

        var kept = new List<FaceDetection>();
        foreach (var candidate in candidates.OrderByDescending(x => x.Confidence))
        {
            if (kept.All(existing => IntersectionOverUnion(candidate.Region, existing.Region) <= iouThreshold))
                kept.Add(candidate);
        }
        return kept;
    }

    private static float IntersectionOverUnion(FaceRegion a, FaceRegion b)
    {
        var left = Math.Max(a.X, b.X);
        var top = Math.Max(a.Y, b.Y);
        var right = Math.Min(a.X + a.Width, b.X + b.Width);
        var bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        var intersection = (long)Math.Max(0, right - left) * Math.Max(0, bottom - top);
        var union = (long)a.Width * a.Height + (long)b.Width * b.Height - intersection;
        return union <= 0 ? 0 : (float)intersection / union;
    }
}
