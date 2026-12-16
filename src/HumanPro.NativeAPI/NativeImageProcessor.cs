using System.Runtime.InteropServices;
using System.IO;
using HumanPro.Application;
using HumanPro.Imaging;

namespace HumanPro.NativeAPI;

/// <summary>P/Invoke adapter for the stable C ABI exported by HumanPro.Engine.</summary>
public sealed class NativeImageProcessor : IImageProcessor
{
    public PixelBuffer Process(ImageProcessingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        // AI enhancement remains unavailable; cleanup uses conservative local outlier correction.
        if (request.Settings.AiStrength != 0)
            throw new NotSupportedException("AI retouch is not implemented yet.");

        if (request.Settings.SmoothingStrength > 0 && request.Mask is null)
            throw new InvalidOperationException("Paint or provide a skin mask before applying skin smoothing.");

        var source = request.Source;
        var output = new byte[source.Pixels.Length];
        var inputHandle = GCHandle.Alloc(source.Pixels, GCHandleType.Pinned);
        var outputHandle = default(GCHandle);
        var maskHandle = default(GCHandle);

        try
        {
            outputHandle = GCHandle.Alloc(output, GCHandleType.Pinned);
            var maskPointer = IntPtr.Zero;
            nuint maskLength = 0;
            if (request.Mask is not null)
            {
                maskHandle = GCHandle.Alloc(request.Mask.Values, GCHandleType.Pinned);
                maskPointer = maskHandle.AddrOfPinnedObject();
                maskLength = (nuint)request.Mask.Values.Length;
            }

            var status = NativeMethods.RetouchBgra8(
                inputHandle.AddrOfPinnedObject(), source.Width, source.Height, source.Stride,
                maskPointer, maskLength, (float)request.Settings.CleanupStrength, (float)request.Settings.SmoothingStrength,
                outputHandle.AddrOfPinnedObject(), (nuint)source.Pixels.Length);

            if (status != 0)
                throw new InvalidOperationException($"Native image engine failed with status {status}.");
        }
        catch (DllNotFoundException ex)
        {
            var loaderDetails = ex.InnerException?.Message;
            var details = string.IsNullOrWhiteSpace(loaderDetails)
                ? ex.Message
                : $"{ex.Message}{Environment.NewLine}Windows loader details: {loaderDetails}";

            throw new InvalidOperationException(
                $"Could not load HumanPro.Engine.dll.{Environment.NewLine}{details}", ex);
        }
        catch (EntryPointNotFoundException ex)
        {
            throw new InvalidOperationException(
                "HumanPro.Engine.dll does not export the required hp_retouch_bgra8 entry point.", ex);
        }
        catch (BadImageFormatException ex)
        {
            throw new InvalidOperationException(
                "HumanPro.Engine.dll has an incompatible architecture or binary format.", ex);
        }
        finally
        {
            if (maskHandle.IsAllocated)
                maskHandle.Free();
            if (outputHandle.IsAllocated)
                outputHandle.Free();
            inputHandle.Free();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new PixelBuffer(source.Width, source.Height, source.Stride, output);
    }

    private static class NativeMethods
    {
        static NativeMethods()
        {
            NativeLibrary.SetDllImportResolver(
                typeof(NativeImageProcessor).Assembly,
                ResolveEngineLibrary);
        }

        private static IntPtr ResolveEngineLibrary(
            string libraryName,
            System.Reflection.Assembly assembly,
            DllImportSearchPath? searchPath)
        {
            if (!string.Equals(libraryName, "HumanPro.Engine.dll", StringComparison.OrdinalIgnoreCase))
                return IntPtr.Zero;

            var appPath = Path.Combine(AppContext.BaseDirectory, "HumanPro.Engine.dll");
            if (!File.Exists(appPath))
            {
                throw new DllNotFoundException(
                    $"HumanPro.Engine.dll is missing from the application folder: {appPath}. " +
                    "Build the Windows desktop project so its CMake target is built and copied beside HumanPro.exe.");
            }

            return NativeLibrary.Load(appPath);
        }

        [DllImport("HumanPro.Engine.dll", EntryPoint = "hp_retouch_bgra8", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int RetouchBgra8(
            IntPtr input, int width, int height, int stride, IntPtr mask, nuint maskLength,
            float cleanupStrength, float smoothingStrength, IntPtr output, nuint bufferLength);
    }
}
