# High-Performance CLI Image Converter (.NET 10.0 + Native AOT)

A production-ready, cross-platform Command Line Interface (CLI) application for bulk image format conversions. It targets **.NET 10.0** and is fully optimized for **Native AOT (Ahead-Of-Time)** compilation, producing a self-contained, single-file executable with no external framework dependencies.

## Key Features

1. **Interactive CLI UI (`Spectre.Console`)**:
   - Modern menus, interactive selection prompts, and text-based path pickers.
   - Built-in verification/validation for source paths and file formats.
   - Beautiful ASCII-art header and clean success/failure summary tables.

2. **High-Performance Concurrent Engine**:
   - Built on `Parallel.ForEachAsync` to utilize all available CPU cores.
   - Automatically sets `MaxDegreeOfParallelism` to `Environment.ProcessorCount`.
   - Low-allocation design to minimize GC pressure during bulk image rendering.
   - Thread-safe reusable slot-based progress tracking.

3. **Dynamic Progress Tracking**:
   - Master progress bar indicating the overall completion percentage of the batch.
   - Concurrent worker progress bars dynamically displaying individual file percentages.

4. **Robust Error Isolation**:
   - Strict try-catch wrapper per file.
   - Failures are caught immediately, isolated, and appended to `converter_errors.log`.
   - The batch continues running without interruption, even if some files are corrupt.

## Tech Stack

- **Framework**: `.NET 10.0`
- **Libraries**:
  - `Spectre.Console` for CLI UI and progress displays.
  - `Magick.NET-Q8-AnyCPU` (ImageMagick wrapper) ensuring support for HEIC, WebP, PNG, JPG, BMP, TIFF.

---

## Getting Started

### Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- C++ build tools (required for compiling native binaries with Native AOT):
  - **Windows**: Visual Studio 2022 with the "Desktop development with C++" workload.
  - **Linux**: Build essentials (`clang`, `zlib1g-dev`, etc.).
  - **macOS**: Xcode Command Line Tools.

### Restoring and Building

To restore dependencies and build the debug binaries:

```powershell
dotnet restore
dotnet build -c Release
```

### Compiling to Native AOT

To package the application into a single-file, self-contained, native executable with Native AOT:

```powershell
# Windows (x64)
dotnet publish ImageConverter/ImageConverter.csproj -c Release -r win-x64 --self-contained

# Linux (x64)
dotnet publish ImageConverter/ImageConverter.csproj -c Release -r linux-x64 --self-contained

# macOS (ARM64)
dotnet publish ImageConverter/ImageConverter.csproj -c Release -r osx-arm64 --self-contained
```

The resulting executable will be located under the `bin/Release/net10.0/[rid]/publish/` folder and is fully independent—no .NET runtime installation is required on the target machine.

---

## How to Use

1. Run the application from your terminal.
2. Select your desired conversion mode:
   - **Convert individual files**: Enter comma-separated file paths (e.g., `C:\Images\pic1.png, C:\Images\pic2.jpg`).
   - **Convert entire directory**: Enter the absolute path to a folder containing images.
3. Select the target output format (`JPG`, `PNG`, `WebP`, `HEIC`, `BMP`).
4. Select the destination directory (option to save in the source folder or a custom path).
5. Watch the concurrent workers process the images in real-time.
6. Review the summary table showing the number of successful and failed files.
7. Check `converter_errors.log` if any failures occurred.
