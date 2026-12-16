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

        // AI and blemish cleanup remain unavailable; never silently pretend to apply them.
        if (request.Settings.CleanupStrength != 0 || request.Settings.AiStrength != 0)
            throw new NotSupportedException("AI retouch and blemish cleanup are not implemented yet.");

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
            if (request.Mask is not null)
            {
                maskHandle = GCHandle.Alloc(request.Mask.Values, GCHandleType.Pinned);
                maskPointer = maskHandle.AddrOfPinnedObject();
            }

            var status = NativeMethods.RetouchBgra8(
                inputHandle.AddrOfPinnedObject(), source.Width, source.Height, source.Stride,
                maskPointer, (float)request.Settings.SmoothingStrength,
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
                "HumanPro.Engine.dll does not export the required hp_process_bgra8 entry point.", ex);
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
            // Resolve from the application directory, independent of the current working directory.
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

            // Preserve the OS loader's detailed error if a dependent runtime DLL is missing.
            return NativeLibrary.Load(appPath);
        }

        [DllImport("HumanPro.Engine.dll", EntryPoint = "hp_retouch_bgra8", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int RetouchBgra8(
            IntPtr input, int width, int height, int stride, IntPtr mask,
            float smoothingStrength, IntPtr output, nuint bufferLength);
    }
}
