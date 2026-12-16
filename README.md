# HumanPro

HumanPro is a new Windows portrait-editing application. The repository starts with a modular C#/.NET 10 WPF solution, a C++20 native engine exposed through a stable C ABI, and Windows CI.

## Current foundation

- Open a single JPEG, PNG, TIFF or BMP image through WIC.
- Normalize the decoded image to BGRA8 and pass it to the native C++ engine using P/Invoke.
- Display the returned pixels and save as JPEG (quality 95), PNG or TIFF.
- Build the C++ engine with CMake and run GoogleTest and xUnit checks.

**Important:** the first native operation is a lossless pass-through. Face detection, AI retouch, skin cleanup/smoothing, masks editing, brush tools, batch processing, ONNX Runtime and installer are not implemented yet. This foundation validates the image pipeline and native boundary; it is not yet a retouch product.

## Build

See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) for Windows prerequisites and build commands. Architecture and module boundaries are documented in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
