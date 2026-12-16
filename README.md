# HumanPro

HumanPro is a Windows portrait-editing application built with C#/.NET 10 WPF, a C++20 native image engine and ONNX Runtime.

## Current implementation

- Open JPEG, PNG, TIFF and BMP images and normalize them to BGRA8.
- Native C ABI image pipeline with conservative, mask-limited edge-aware smoothing.
- Mask buffer contract: 0 protects a pixel, 255 applies the effect.
- ONNX Runtime DirectML execution with CPU fallback.
- Optional Face Parsing BiSeNet model download to the user-local model directory. The downloaded ONNX file is pinned by byte length and SHA-256 before it is accepted.
- Save JPEG (quality 95), PNG or TIFF without overwriting the source by default.

## AI model

The optional **Face Parsing BiSeNet** model provides 19 facial parsing classes, including skin, brows, eyes, nose, lips, hair and background. It is approximately 50.7 MB and is downloaded on demand; model weights are not bundled in the application.

- Model source: [clibdev/face-parsing.PyTorch release 1.0.0](https://github.com/clibdev/face-parsing.PyTorch/releases/tag/1.0.0)
- Model SHA-256: `37cc52ffdf0ccb45a555a4a1a52d59266959da5cee981c244177d9768447ff37`
- License: MIT; retain upstream attribution and license notice.
- Runtime: Microsoft ONNX Runtime DirectML 1.24.4; DirectML is attempted first and CPU execution is the fallback.

The model inference service currently generates a skin-only mask from RGB24 input. The WPF flow still needs to connect this generated mask to the retouch request and expose mask preview/brush refinement. Face parsing is not face detection, and the current native smoother is not a pore-aware professional retouch algorithm.

## Build

See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) for Windows prerequisites and commands. Architecture and module boundaries are documented in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
