# Development

## Prerequisites

- Windows 10/11 x64
- .NET 10 SDK
- Visual Studio 2022 Build Tools with Desktop development with C++
- CMake 3.24 or newer

## Build

From the repository root:

```powershell
dotnet restore HumanPro.sln
dotnet build HumanPro.sln -c Release
dotnet test HumanPro.sln -c Release
ctest --test-dir artifacts/native -C Release --output-on-failure
```

The WPF project configures and builds the C++ engine as part of its Windows build. The native CMake configure step downloads GoogleTest for the native test target.

## Scope of the first foundation

Open a single JPEG, PNG, TIFF or BMP image, normalize it to BGRA8, pass it through the native C ABI unchanged, display the result and save as JPEG/PNG/TIFF. No portrait detection or retouching is implemented in this foundation commit.
