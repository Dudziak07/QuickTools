# QuickTools — High-Performance Offline Multi-Tool Box

[![CI](https://github.com/Dudziak07/QuickTools/actions/workflows/ci.yml/badge.svg)](https://github.com/Dudziak07/QuickTools/actions/workflows/ci.yml)
[![.NET Version](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![React Version](https://img.shields.io/badge/React-19.3-61DAFB?logo=react)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-7.1-3178C6?logo=typescript)](https://www.typescriptlang.org/)
[![Vite](https://img.shields.io/badge/Vite-8.4-646CFF?logo=vite)](https://vite.dev/)
[![pnpm](https://img.shields.io/badge/pnpm-10%2B-F69220?logo=pnpm)](https://pnpm.io/)
[![Docker](https://img.shields.io/badge/Docker-Ready-2496ED?logo=docker)](https://www.docker.com/)
[![License: Source-Available](https://img.shields.io/badge/License-Source--Available-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20Linux%20(Docker)-lightgrey)]()

**QuickTools** is a high-performance, privacy-first desktop utility and self-hosted web service written in modern **C# (.NET 11)** with **React 19**. It combines bulk multi-threaded image format conversion, low-level PDF manipulation, and multi-format lossless file compression into a unified, zero-telemetry tool.

All file processing happens **100% locally on your machine or home server** — no cloud uploads, no subscriptions, no file size limitations.

---

## 🚀 Key Flavors

QuickTools is architected as a modular system with two distinct user interfaces powered by a shared core library (`QuickTools.Core`):

1. **QuickTools Desktop (Windows WPF)**:
   * Compiled as a **Self-Contained Single-File Executable (`.exe`)**.
   * Runs natively on Windows 10/11 without requiring the .NET Runtime or SDK to be installed.
   * Native Windows Drag & Drop, batch cancellation support, system dark/light theme detection, and Polish/English localization.
2. **QuickTools Web (Self-Hosted Docker Service)**:
   * ASP.NET Core Minimal API + responsive React 19 / TypeScript 7 SPA with Polish and English localization and Light/Dark/System theme switcher.
   * Full feature parity with Desktop for images, file compression, and all 9 PDF tools (including multi-file batch uploads with instant ZIP download or direct local/server disk output).
   * Interactive OpenAPI reference and Scalar UI (`/scalar/v1`) for developer exploration and automation.
   * Concurrency Rate Limiter and RFC 7807 Problem Details for self-hosted stability.
   * Perfect for home servers (**Proxmox, Mini PC, Raspberry Pi, Unraid, TrueNAS**).
   * Mobile-friendly interface — convert and compress photos directly from your smartphone browser over your home LAN or VPN without draining phone battery.

---

## 📸 Preview

| QuickTools Desktop (Windows) | QuickTools Web (Self-Hosted) |
| :---: | :---: |
| ![QuickTools Desktop Demo](docs/screenshots/demo-desktop.gif) | ![QuickTools Web Demo](docs/screenshots/demo-web.gif) |

<details>
<summary>More screenshots (Light Mode, Command Palette, Mobile)</summary>

| Light Mode | Command Palette (`Ctrl+K`) | Mobile View |
| :---: | :---: | :---: |
| ![Web Light Mode](docs/screenshots/web-converter-light.png) | ![Web Command Palette](docs/screenshots/web-command-palette.png) | ![Web Mobile](docs/screenshots/web-mobile.png) |

</details>

---

## 🛠️ Feature Matrix

### 1. 🖼️ Bulk Image Converter
* **Parallel Processing**: Powered by `Parallel.ForEachAsync`, scaling across all CPU cores for maximum throughput.
* **Format Support**: Apple HEIC, WebP, PNG, JPEG, BMP, TIFF, GIF, ICO, and TGA (via ImageMagick).
* **Direct Server Output**: Optional server/local folder path destination to skip downloading large ZIP files when running locally.
* **Real-Time Monitoring**: Per-file progress tracking, size calculation, and error logging.

### 2. 📄 PDF Utilities
* **Merge PDFs**: Combine multiple PDF documents in custom order with Drag & Drop reordering.
* **Split PDFs**: Split documents into individual single-page files or fixed-size multi-page chunks.
* **Extract Pages**: Extract specific pages or ranges (e.g. `1-4, 6, 8-10`) into a new PDF.
* **Insert Blank Pages**: Add blank pages after specific page numbers or at the beginning.
* **Encrypt PDFs**: Protect documents with 128-bit/256-bit password security and permission controls.
* **Decrypt PDFs**: Remove password encryption from protected PDF files with password verification.
* **PDF to Images**: Render/extract PDF pages into high-resolution PNG, JPG, or WebP images with configurable DPI.
* **Images to PDF**: Create multi-page PDFs from arbitrary image sequences with automated page dimension matching.
* **Rotate Pages**: Rotate whole documents or selected ranges by 90°, 180°, or 270° clockwise.

### 3. 📦 Universal File Compressor
* **Smart Size Safety Guarantee**: If the compressed file is larger or equal to the original, QuickTools automatically preserves the original file. No file ever increases in size.
* **PDF Optimization**: Low-level stream deduplication, Flate/DCTDecode stream optimization, and image downsampling with Paeth and PNG/TIFF predictor decoding.
* **Images**: Lossless EXIF/metadata stripping, progressive JPEG encoding, WebP lossless mode, and configurable quantization.
* **Office Documents (`.docx`, `.xlsx`, `.pptx`)**: Recompresses OpenXML zip structures with `CompressionLevel.SmallestSize`, strips author metadata, and compresses embedded media.
* **Vector Graphics (`.svg`)**: XML optimization, stripping Inkscape/Sodipodi editor attributes and comments.
* **Video (`.mp4`)**: High-efficiency H.264/AAC compression using external FFmpeg with optional Intel QuickSync hardware acceleration.
* **Safe Code Minification**: Formats `.json` and `.xml` losslessly without extra whitespace.

---

## 🏗️ Architecture & Engineering Design

```text
QuickTools/
├── src/
│   ├── QuickTools.Core/           # Pure decoupled domain library (.NET 11)
│   │   ├── Abstractions/          # IPdfService, IImageService, IFileCompressionService, IVideoService
│   │   ├── Services/              # Engine implementations (PdfService, ImageService, etc.)
│   │   ├── Models/                # CompressionResult, CompressionOptions, PdfRotationAngle
│   │   └── Extensions/            # ServiceCollectionExtensions (AddQuickToolsCore)
│   │
│   ├── QuickTools.Desktop/        # Windows WPF Desktop Application (.NET 11)
│   │   ├── App.xaml / App.xaml.cs # WPF Application Lifecycle & Dependency Injection
│   │   ├── MainWindow.xaml / .cs  # Declarative XAML navigation shell and layout
│   │   ├── Common/                # ObservableObject, RelayCommand, AsyncRelayCommand
│   │   ├── ViewModels/            # MVVM ViewModels (Compressor, ImageConverter, PdfTools, Settings)
│   │   ├── Views/                 # UserControls (ImageConverterView, PdfToolsView, CompressorView, SettingsView)
│   │   ├── Themes/                # DarkTheme.xaml, LightTheme.xaml, Styles.xaml
│   │   ├── Localization/          # Strings.en.xaml, Strings.pl.xaml (Dynamic UI localization)
│   │   └── ThemeAndLocaleManager  # Dynamic Dark/Light brush manager & PL/EN resources
│   │
│   └── QuickTools.Web/            # Self-hosted Web service & container
│       ├── Program.cs             # ASP.NET Core Minimal API with Rate Limiting & Problem Details
│       └── client/                # React 19 + TypeScript 7 + Vite 8 SPA (Bilingual PL/EN)
│           ├── src/components/    # Sidebar, CommandPalette, DropZone (multi-file drag-drop with reordering)
│           ├── src/components/tabs# CompressorTab, ConverterTab, PdfTab (all 9 PDF tools)
│           └── src/i18n/          # Polish and English dictionary mappings
│
├── tests/
│   ├── QuickTools.Core.Tests/     # xUnit test suite (Edge cases, PDF ranges, SVG/JSON minification)
│   ├── QuickTools.Desktop.Tests/  # Desktop ViewModel and localization tests
│   └── QuickTools.Web.Tests/      # Web integration tests with WebApplicationFactory
│
├── .github/
│   ├── workflows/
│   │   ├── ci.yml                 # Automated build, test, coverage, Docker build & security scan
│   │   └── release.yml            # Auto-publish single-file .exe and Docker images
│   └── dependabot.yml             # Weekly automated dependency audits
│
├── docs/
│   └── screenshots/               # Desktop & Web screenshots and demo GIFs
├── Directory.Build.props          # Centralized .NET build configuration and metadata
├── Dockerfile                     # Multi-stage container build with FFmpeg
├── docker-compose.yml             # 1-command deployment for Proxmox / Mini PC
├── CHANGELOG.md                   # Keep a Changelog release history
├── LICENSE                        # QuickTools Source-Available License 1.0
└── README.md
```

### Key Engineering Decisions
* **Strict Separation of Concerns**: `QuickTools.Core` contains zero UI dependencies. The exact same business logic executes in both the WPF desktop app and the Linux Docker container.
* **Feature Parity**: QuickTools Web provides complete feature parity with Desktop for all core capabilities: bulk image conversion with automatic ZIP packaging, universal file compression (single & batch), and the complete 9-operation PDF manipulation suite.
* **Dependency Injection & Testability**: Services are registered via `services.AddQuickToolsCore()`. The Web API exposes endpoints tested end-to-end via `WebApplicationFactory` integration tests.
* **Resilience & Protection**: Built-in Concurrency Rate Limiter and RFC 7807 Problem Details protect the self-hosted Web API from memory spikes during heavy batch processing.
* **Memory & Stream Efficiency**: PDF streams and image buffers are handled via memory streams and disposable wrappers, preventing memory leaks during large batch runs.

---

## 🐳 Self-Hosting with Docker (Proxmox / Mini PC)

You can run QuickTools as a lightweight container on your home server in seconds.

### Quick Start with Docker Compose
```yaml
services:
  quicktools:
    image: ghcr.io/dudziak07/quicktools:latest
    container_name: quicktools-web
    restart: unless-stopped
    ports:
      - "8080:8080"
    deploy:
      resources:
        limits:
          cpus: "2.0"
          memory: 1536M
    # Optional hardware acceleration for Intel QuickSync:
    # devices:
    #   - /dev/dri:/dev/dri
```

Start the container:
```bash
docker compose up -d
```

Open your browser at `http://<your-server-ip>:8080` (or access via your home VPN / Tailscale).

---

## 📦 Downloads & Updates

* **Windows Desktop**: Pre-built single-file executables are published on the [GitHub Releases](https://github.com/Dudziak07/QuickTools/releases) page in two editions:
  * **Standalone (Recommended)**: `QuickTools-win-x64.exe` / `.zip` — self-contained with .NET 11 and ReadyToRun (R2R) precompilation, no installation required.
  * **Framework-Dependent**: `QuickTools-win-x64-framework-dependent.exe` / `.zip` — ~6x smaller download for systems that already have the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) installed.
* **Integrity Verification**: Each release includes `SHA256SUMS.txt` so you can verify downloaded binaries with `Get-FileHash .\QuickTools-win-x64.exe -Algorithm SHA256`.
* **Checking for Updates**: QuickTools runs completely offline with zero telemetry; check the Releases page periodically for new versions and changelog notes.

---

## 💻 Building from Source

### Prerequisites
* [.NET 11.0 SDK](https://dotnet.microsoft.com/download)
* [Node.js](https://nodejs.org/) (v24 LTS or v26) and [pnpm](https://pnpm.io/) (v10+)
* Windows 10/11 (for WPF Desktop application)

### Build Solution & Run Tests
```powershell
# Restore and build all .NET projects
dotnet build QuickTools.sln

# Run unit tests
dotnet test QuickTools.sln
```

### Build Web Client (React 19 + Vite 8)
```powershell
# Install dependencies and compile static SPA
cd src/QuickTools.Web/client
pnpm install
pnpm run build
cd ../../..
```

### Publish Desktop Single-File Executable
```powershell
# Standalone (includes .NET 11 runtime, ReadyToRun)
dotnet publish src/QuickTools.Desktop/QuickTools.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:IncludeAllContentForSelfExtract=true

# Framework-Dependent (smaller, uses system .NET 11 Desktop Runtime)
dotnet publish src/QuickTools.Desktop/QuickTools.Desktop.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false -p:IncludeAllContentForSelfExtract=true
```
The ready-to-use executable will be placed in:
`src/QuickTools.Desktop/bin/Release/net11.0-windows/win-x64/publish/QuickTools.exe`

---

## 🗺️ Roadmap

* Optional manual update check notification in Desktop Settings (via GitHub Releases API).
* PDF OCR text-layer extraction and batch watermarking.
* Hardware-accelerated video & image batch presets.
* Multi-architecture (`linux/amd64` + `linux/arm64`) Docker images for Raspberry Pi and ARM servers.

---

## 📄 License

This project is licensed under the [QuickTools Source-Available License 1.0](LICENSE).
* **Safe Harbor for Recruiters & Employers**: Freely clone, inspect, compile, and run for technical candidate evaluation.
* **Non-Commercial Personal Use & Study**: Permitted on private workstations and private home networks (LAN / personal VPN, not exposed to third parties).
* **Commercial & SaaS Exploitation**: Strictly prohibited without an explicit commercial license.

External dependencies and tools:
* **Magick.NET**: Apache 2.0 License.
* **PDFsharp**: MIT License.
* **FFmpeg**: LGPL v2.1+ / GPL v2+.
