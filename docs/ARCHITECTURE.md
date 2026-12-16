# HumanPro architecture

## Goals

HumanPro is a new Windows desktop portrait editor. The solution separates UI, use cases, domain types, infrastructure, AI metadata, image buffers, masks, retouch settings and the native processing boundary. C# does not expose OpenCV or C++ implementation types.

## Project responsibilities

| Project | Responsibility |
|---|---|
| HumanPro.Desktop | WPF presentation and user interaction |
| HumanPro.Application | Use-case contracts, including image processing |
| HumanPro.Domain | Core document model |
| HumanPro.Infrastructure | User-local paths and platform services |
| HumanPro.AI | AI model metadata and future ONNX session lifecycle |
| HumanPro.Engine | C++20 native image engine and stable C ABI |
| HumanPro.Imaging | Pixel buffer and image representation |
| HumanPro.Masks | Single-channel mask representation |
| HumanPro.Retouch | Non-destructive retouch parameter models |
| HumanPro.NativeAPI | P/Invoke adapter; no native C++ classes cross the boundary |

## Native boundary

HumanPro.NativeAPI pins managed BGRA8 bytes and calls hp_process_bgra8 from HumanPro.Engine.dll. The ABI uses fixed-width integers, pointers and size_t; it returns integer status codes. C++ implementation details and third-party image types remain private.

The first engine operation is intentionally a lossless pass-through. This validates image loading, memory layout, P/Invoke, native execution and export without claiming that retouch algorithms exist yet. Cancellation is checked before and after the synchronous native call; interruption inside the first native operation is not yet supported.

## Image flow (stage 1)

1. WPF decodes a selected image using WIC-backed BitmapDecoder.
2. The image is normalized to 8-bit BGRA pixels.
3. PixelBuffer validates dimensions, stride and byte count.
4. IImageProcessor dispatches to the P/Invoke adapter.
5. The native engine validates arguments and copies the pixel buffer without changing it.
6. WPF creates a frozen preview and exports JPEG (quality 95), PNG or TIFF through WIC encoders.

## Build and tests

- .NET 10 SDK and Windows Desktop targeting pack are required for WPF.
- CMake 3.24+ and a C++20 MSVC toolchain are required for the native DLL.
- The desktop project invokes CMake on Windows and copies the resulting DLL beside the application.
- C++ tests use GoogleTest fetched at configure time; managed tests use xUnit.
- GitHub Actions builds and tests on windows-latest.

## Planned, not yet implemented

Face detection/landmarks/segmentation, OpenCV-based cleanup and smoothing, brush tools, undo history, batch queue/export, ONNX Runtime, DirectML, CPU/GPU selection, model downloads and SHA-256 verification, RetouchFormer evaluation, WiX installer, color-management controls and high-resolution tiled processing. Model licensing and redistribution rights must be reviewed before any model is bundled or offered for download.
