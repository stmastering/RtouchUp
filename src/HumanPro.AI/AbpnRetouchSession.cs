using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace HumanPro.AI;

/// <summary>
/// Runs Alibaba DAMO ABPN's learned blend-layer generator on face crops.
/// The existing face parser mask remains authoritative and is never modified.
/// </summary>
public sealed class AbpnRetouchSession : IDisposable
{
    private const int InputSize = 512;
    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly string _outputName;

    public AbpnRetouchSession(string modelPath, bool preferDirectMl = true)
    {
        if (!File.Exists(modelPath)) throw new FileNotFoundException("ABPN generator is not installed.", modelPath);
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
        _outputName = _session.OutputMetadata.Keys.Single();
    }

    /// <summary>Applies ABPN only to pixels selected by the already validated skin mask.</summary>
    public byte[] Retouch(ReadOnlySpan<byte> bgra, int width, int height, int stride,
        ReadOnlySpan<byte> skinMask, IReadOnlyList<FaceRegion> faces, float strength = 0.55f)
    {
        if (width <= 0 || height <= 0 || stride < width * 4 || bgra.Length < stride * height ||
            skinMask.Length != checked(width * height))
            throw new ArgumentException("Invalid BGRA image or skin mask.");
        if (!float.IsFinite(strength) || strength is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(strength));

        var output = bgra.ToArray();
        if (strength <= 0) return output;
        foreach (var face in faces)
        {
            face.Validate(width, height);
            var side = Math.Max(face.Width, face.Height);
            var cropSide = Math.Max(1, (int)Math.Ceiling(side * 1.5));
            var centerX = face.X + face.Width / 2.0;
            var centerY = face.Y + face.Height / 2.0;
            var left = (int)Math.Floor(centerX - cropSide / 2.0);
            var top = (int)Math.Floor(centerY - cropSide / 2.0);
            var tensor = new DenseTensor<float>(new[] { 1, 3, InputSize, InputSize });
            for (var y = 0; y < InputSize; y++)
            for (var x = 0; x < InputSize; x++)
            {
                var sx = Math.Clamp(left + (int)((x + 0.5) * cropSide / InputSize), 0, width - 1);
                var sy = Math.Clamp(top + (int)((y + 0.5) * cropSide / InputSize), 0, height - 1);
                var p = sy * stride + sx * 4;
                tensor[0, 0, y, x] = bgra[p + 2] / 127.5f - 1f;
                tensor[0, 1, y, x] = bgra[p + 1] / 127.5f - 1f;
                tensor[0, 2, y, x] = bgra[p] / 127.5f - 1f;
            }

            using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) });
            var blend = results.Single(x => x.Name == _outputName).AsTensor<float>();
            if (blend.Dimensions.Length != 4 || blend.Dimensions[0] != 1 ||
                blend.Dimensions[1] != 3 || blend.Dimensions[2] != InputSize ||
                blend.Dimensions[3] != InputSize)
                throw new InvalidDataException("Unexpected ABPN blend-layer output shape.");

            var x0 = Math.Max(0, left);
            var y0 = Math.Max(0, top);
            var x1 = Math.Min(width, left + cropSide);
            var y1 = Math.Min(height, top + cropSide);
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var mask = skinMask[y * width + x] / 255f;
                if (mask <= 0) continue;
                var mx = Math.Clamp((int)((x - left + 0.5) * InputSize / cropSide), 0, InputSize - 1);
                var my = Math.Clamp((int)((y - top + 0.5) * InputSize / cropSide), 0, InputSize - 1);
                var p = y * stride + x * 4;
                var alpha = mask * strength;
                for (var c = 0; c < 3; c++)
                {
                    var original = bgra[p + (2 - c)] / 255f;
                    var mg = Math.Clamp((blend[0, c, my, mx] - 0.5f) * strength + 0.5f, 0f, 1f);
                    var retouched = (1f - 2f * mg) * original * original + 2f * mg * original;
                    var value = original + (retouched - original) * alpha;
                    output[p + (2 - c)] = (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
                }
            }
        }
        return output;
    }

    public void Dispose() => _session.Dispose();
}
