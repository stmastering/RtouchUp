using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace HumanPro.AI;

/// <summary>A detected face rectangle in source-image pixel coordinates.</summary>
public readonly record struct FaceRegion(int X, int Y, int Width, int Height)
{
    public FaceRegion Validate(int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0 || imageHeight <= 0 ||
            X < 0 || Y < 0 || Width <= 0 || Height <= 0 ||
            (long)X + Width > imageWidth || (long)Y + Height > imageHeight)
            throw new ArgumentOutOfRangeException(nameof(FaceRegion), "Face region must be a non-empty rectangle inside the source image.");
        return this;
    }
}

/// <summary>Runs the 19-class BiSeNet face parser and returns a byte mask (255 = skin).</summary>
/// <remarks>Use the overload accepting FaceDetectionSession for automatic face detection, or supply face rectangles explicitly.</remarks>
public sealed class FaceParsingSession : IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly string _outputName;
    private readonly int _inputWidth;
    private readonly int _inputHeight;

    public FaceParsingSession(string modelPath, bool preferDirectMl = true)
    {
        if (!File.Exists(modelPath)) throw new FileNotFoundException("Face parsing model is not installed.", modelPath);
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

        _inputName = _session.InputMetadata.Keys.First();
        _outputName = _session.OutputMetadata.Keys.First();
        var dimensions = _session.InputMetadata[_inputName].Dimensions;
        _inputHeight = dimensions.Length == 4 && dimensions[2] > 0 ? dimensions[2] : 512;
        _inputWidth = dimensions.Length == 4 && dimensions[3] > 0 ? dimensions[3] : 512;
    }

    /// <summary>
    /// Creates a full-image skin mask from detected face rectangles. Each face is expanded
    /// to a square crop (preserving aspect ratio), parsed independently, and mapped back
    /// only into its original face bounds. Multiple faces are merged into one mask.
    /// </summary>
    public byte[] CreateSkinMask(ReadOnlySpan<byte> rgb, int width, int height,
        IReadOnlyList<FaceRegion> faces)
    {
        ValidateImage(rgb, width, height);
        ArgumentNullException.ThrowIfNull(faces);
        var mask = new byte[checked(width * height)];
        foreach (var face in faces)
        {
            face.Validate(width, height);
            var side = Math.Max(face.Width, face.Height);
            var left = face.X + (face.Width - side) / 2;
            var top = face.Y + (face.Height - side) / 2;
            var cropMask = InferSquareCrop(rgb, width, height, left, top, side);

            // Map the square model result back to the face rectangle only. This avoids
            // accidentally marking hair/background in the expanded context as skin.
            for (var y = face.Y; y < face.Y + face.Height; y++)
            for (var x = face.X; x < face.X + face.Width; x++)
            {
                var sx = Math.Clamp((int)(((x - left) + 0.5) * _inputWidth / side), 0, _inputWidth - 1);
                var sy = Math.Clamp((int)(((y - top) + 0.5) * _inputHeight / side), 0, _inputHeight - 1);
                if (cropMask[sy * _inputWidth + sx] != 0)
                    mask[y * width + x] = 255;
            }
        }
        return mask;
    }

    /// <summary>Detects faces automatically, then builds a full-image skin mask.</summary>
    public byte[] CreateSkinMask(ReadOnlySpan<byte> rgb, int width, int height,
        FaceDetectionSession detector, float confidenceThreshold = 0.7f)
    {
        ArgumentNullException.ThrowIfNull(detector);
        var detections = detector.Detect(rgb, width, height, confidenceThreshold);
        return CreateSkinMask(rgb, width, height, detections.Select(x => x.Region).ToArray());
    }

    private byte[] InferSquareCrop(ReadOnlySpan<byte> rgb, int imageWidth, int imageHeight,
        int left, int top, int side)
    {
        var tensor = new DenseTensor<float>(new[] { 1, 3, _inputHeight, _inputWidth });
        for (var y = 0; y < _inputHeight; y++)
        for (var x = 0; x < _inputWidth; x++)
        {
            var sourceX = Math.Clamp(left + (int)((x + 0.5) * side / _inputWidth), 0, imageWidth - 1);
            var sourceY = Math.Clamp(top + (int)((y + 0.5) * side / _inputHeight), 0, imageHeight - 1);
            var offset = (sourceY * imageWidth + sourceX) * 3;
            tensor[0, 0, y, x] = (rgb[offset] / 255f - 0.485f) / 0.229f;
            tensor[0, 1, y, x] = (rgb[offset + 1] / 255f - 0.456f) / 0.224f;
            tensor[0, 2, y, x] = (rgb[offset + 2] / 255f - 0.406f) / 0.225f;
        }

        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) });
        var logits = results.First(x => x.Name == _outputName).AsTensor<float>();
        if (logits.Dimensions.Length != 4 || logits.Dimensions[0] != 1 || logits.Dimensions[1] < 2)
            throw new InvalidDataException("Unexpected face parser output tensor.");
        var classes = logits.Dimensions[1];
        var outputHeight = logits.Dimensions[2];
        var outputWidth = logits.Dimensions[3];
        var lowResolution = new byte[checked(outputWidth * outputHeight)];
        for (var y = 0; y < outputHeight; y++)
        for (var x = 0; x < outputWidth; x++)
        {
            var bestClass = 0;
            var bestScore = float.NegativeInfinity;
            for (var c = 0; c < classes; c++)
            {
                var score = logits[0, c, y, x];
                if (score > bestScore) { bestScore = score; bestClass = c; }
            }
            lowResolution[y * outputWidth + x] = bestClass == 1 ? (byte)255 : (byte)0;
        }

        // Normalize output dimensions before the caller maps it into source coordinates.
        var mask = new byte[checked(_inputWidth * _inputHeight)];
        for (var y = 0; y < _inputHeight; y++)
        for (var x = 0; x < _inputWidth; x++)
        {
            var sx = Math.Min(outputWidth - 1, (int)((x + 0.5) * outputWidth / _inputWidth));
            var sy = Math.Min(outputHeight - 1, (int)((y + 0.5) * outputHeight / _inputHeight));
            mask[y * _inputWidth + x] = lowResolution[sy * outputWidth + sx];
        }
        return mask;
    }

    private static void ValidateImage(ReadOnlySpan<byte> rgb, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgb.Length != checked(width * height * 3))
            throw new ArgumentException("Expected tightly packed RGB24 image data.", nameof(rgb));
    }

    public void Dispose() => _session.Dispose();
}
