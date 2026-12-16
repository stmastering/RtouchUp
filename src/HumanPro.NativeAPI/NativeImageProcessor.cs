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

        // The current native engine is intentionally a lossless pass-through.
        // Never silently accept effect settings or a mask that it cannot apply.
        if (request.Mask is not null ||
            request.Settings.CleanupStrength != 0 ||
            request.Settings.SmoothingStrength != 0 ||
            request.Settings.AiStrength != 0)
        {
            throw new NotSupportedException(
                "The native engine currently supports pass-through only; masks and retouch effects are not implemented.");
        }

        var source = request.Source;
        var output = new byte[source.Pixels.Length];
        var inputHandle = GCHandle.Alloc(source.Pixels, GCHandleType.Pinned);
        var outputHandle = default(GCHandle);

        try
        {
            outputHandle = GCHandle.Alloc(output, GCHandleType.Pinned);
            var status = NativeMethods.ProcessBgra8(
                inputHandle.AddrOfPinnedObject(),
                source.Width,
                source.Height,
                source.Stride,
                outputHandle.AddrOfPinnedObject(),
                (nuint)source.Pixels.Length);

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

        [DllImport("HumanPro.Engine.dll", EntryPoint = "hp_process_bgra8", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int ProcessBgra8(
            IntPtr input,
            int width,
            int height,
            int stride,
            IntPtr output,
            nuint bufferLength);
    }
}
