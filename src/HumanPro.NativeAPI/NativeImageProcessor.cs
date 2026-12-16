using System.Runtime.InteropServices;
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
            throw new InvalidOperationException(
                "HumanPro.Engine.dll was not found. Build the native CMake target first.", ex);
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
