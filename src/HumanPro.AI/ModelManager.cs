using System.Net.Http;
using System.Security.Cryptography;

namespace HumanPro.AI;

public sealed record AiModelDescriptor(
    string Id, string DisplayName, string FileName, Uri DownloadUri,
    long ExpectedLength, string Sha256, string License, string LicenseUrl,
    string Description);

public sealed class ModelManager
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };
    public static AiModelDescriptor FaceParsingBiSeNet { get; } = new(
        "face-parsing-bisenet", "Face Parsing BiSeNet", "face-parsing-bisenet.onnx",
        new Uri("https://github.com/clibdev/face-parsing.PyTorch/releases/download/1.0.0/face-parsing-bisenet.onnx"),
        53_203_592,
        "37cc52ffdf0ccb45a555a4a1a52d59266959da5cee981c244177d9768447ff37",
        "MIT", "https://github.com/clibdev/face-parsing.PyTorch/blob/master/LICENSE",
        "19-class facial parsing: skin, eyes, brows, nose, lips, hair and background.");

    public static AiModelDescriptor UltraFaceRfb320 { get; } = new(
        "ultraface-rfb-320", "UltraFace RFB 320", "ultraface-rfb-320.onnx",
        new Uri("https://github.com/clibdev/Ultra-Light-Fast-Generic-Face-Detector-1MB/releases/download/1.0.0/ultraface-rfb-320.onnx"),
        1_231_012,
        "8611231d4e6c1f3cda9eb5365518ab1c230df71090c11ed8e701b6ab9b7c58bd",
        "MIT", "https://github.com/clibdev/Ultra-Light-Fast-Generic-Face-Detector-1MB/blob/master/LICENSE",
        "Ultra-lightweight 320x240 face detector; RGB input normalized with mean 127 and scale 1/128.");

    private readonly string _rootDirectory;
    public ModelManager(string? rootDirectory = null)
    {
        _rootDirectory = rootDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HumanPro", "Models");
    }

    public string GetModelPath(AiModelDescriptor model) => Path.Combine(_rootDirectory, model.FileName);
    public async Task<bool> IsInstalledAsync(AiModelDescriptor model, CancellationToken cancellationToken = default)
    {
        var path = GetModelPath(model);
        if (!File.Exists(path) || new FileInfo(path).Length != model.ExpectedLength) return false;
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(model.Sha256));
    }

    public async Task<string> InstallAsync(AiModelDescriptor model, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.DownloadUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("AI model downloads must use HTTPS.");
        Directory.CreateDirectory(_rootDirectory);
        var destination = GetModelPath(model);
        var temporary = destination + ".download";
        try
        {
            using var response = await Client.GetAsync(model.DownloadUri,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length != model.ExpectedLength)
                throw new InvalidDataException($"Unexpected model size: {length} bytes.");
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, true))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[128 * 1024];
                long total = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > model.ExpectedLength) throw new InvalidDataException("Model exceeds its pinned size.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    if (model.ExpectedLength > 0) progress?.Report((double)total / model.ExpectedLength);
                }
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                var actualHash = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (total != model.ExpectedLength || !CryptographicOperations.FixedTimeEquals(
                    Convert.FromHexString(actualHash), Convert.FromHexString(model.Sha256)))
                    throw new InvalidDataException("Downloaded model failed SHA-256 or size verification.");
            }
            File.Move(temporary, destination, true);
            return destination;
        }
        catch
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            throw;
        }
    }
}
