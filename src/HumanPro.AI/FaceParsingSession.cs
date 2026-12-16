using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace HumanPro.AI;

/// <summary>Runs the 19-class BiSeNet face parser and returns a byte mask (255 = skin).</summary>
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

    public byte[] CreateSkinMask(ReadOnlySpan<byte> rgb, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgb.Length != checked(width * height * 3))
            throw new ArgumentException("Expected tightly packed RGB24 image data.", nameof(rgb));

        var tensor = new DenseTensor<float>(new[] { 1, 3, _inputHeight, _inputWidth });
        for (var y = 0; y < _inputHeight; y++)
        {
            var sourceY = Math.Min(height - 1, (int)((y + 0.5) * height / _inputHeight));
            for (var x = 0; x < _inputWidth; x++)
            {
                var sourceX = Math.Min(width - 1, (int)((x + 0.5) * width / _inputWidth));
                var offset = (sourceY * width + sourceX) * 3;
                tensor[0, 0, y, x] = (rgb[offset] / 255f - 0.485f) / 0.229f;
                tensor[0, 1, y, x] = (rgb[offset + 1] / 255f - 0.456f) / 0.224f;
                tensor[0, 2, y, x] = (rgb[offset + 2] / 255f - 0.406f) / 0.225f;
            }
        }

        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) });
        var logits = results.First(x => x.Name == _outputName).AsTensor<float>();
        if (logits.Dimensions.Length != 4 || logits.Dimensions[1] < 2)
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

        var mask = new byte[checked(width * height)];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var sx = Math.Min(outputWidth - 1, (int)((x + 0.5) * outputWidth / width));
            var sy = Math.Min(outputHeight - 1, (int)((y + 0.5) * outputHeight / height));
            mask[y * width + x] = lowResolution[sy * outputWidth + sx];
        }
        return mask;
    }

    public void Dispose() => _session.Dispose();
}
