# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.2.0] - Unreleased

### Added
- **Dual Desktop Release Artifacts**: GitHub Releases now ship both **Standalone** (`QuickTools-win-x64.exe` / `.zip`, self-contained with .NET 11) and **Framework-Dependent** (`QuickTools-win-x64-framework-dependent.exe` / `.zip`, smaller download for systems with .NET 11 Desktop Runtime installed), both included in `SHA256SUMS.txt`.
- **ReadyToRun (R2R) Precompilation**: Enabled `PublishReadyToRun` on Standalone `QuickTools.Desktop` builds (with `IncludeAllContentForSelfExtract=true` for .NET 11 WPF IJW single-file compatibility) to speed up startup; Framework-Dependent builds use the system's precompiled .NET 11 Desktop Runtime directly.

### Changed
- **Upgraded to .NET 11 & C# 15**: Updated all projects, tests, Docker images (`sdk:11.0` / `aspnet:11.0`), GitHub Actions workflows, and Dependabot rules to `.NET 11` and `11.0.1` Microsoft packages (keeping `PdfSharp 6.2.4` MIT and `Magick.NET-Q8-AnyCPU 15.1.2` Apache-2.0).
- **Performance & Language Optimizations**: Switched static extension lookup tables to `FrozenSet<string>`, removed unnecessary `.ToLowerInvariant()` allocations in `FileCompressionService`, and adopted C# 15 collection expression arguments (`[with(...)]`) for pre-sized collections in `ImageService` and `QuickTools.Web`.

### Fixed
- **PDF Stream Warnings**: Replaced obsolete `TryUnfilter()` calls with `TryUncompress()` in `PdfService.cs` to achieve zero compiler warnings.

## [1.1.0] - 2026-12-27

### Added
- **Full 9-Tool PDF Suite (Desktop & Web)**: Added Split PDF, Decrypt PDF, PDF to Images (configurable DPI & format), and Images to PDF alongside Merge, Extract, Insert Blank Page, Encrypt, and Rotate.
- **Direct Server Output Mode**: Option in Web UI and API endpoints to write processed outputs directly to a local/server directory instead of downloading ZIP archives.
- **Web Theme Switcher & Branding**: Added Light, Dark, and System theme switcher, dynamic favicons, and version footer in the React SPA.
- **Command Palette & Image Thumbnails (Web)**: Added keyboard-first `Ctrl+K` / `Cmd+K` Command Palette, 2-column workspace shell, mobile bottom navigation, and live image thumbnail previews.
- **Windows 11 Native Titlebar & Shortcuts (Desktop)**: Synchronized DWM immersive dark/light titlebar with app theme, lowered minimum window width for split-screen snap, and added `Ctrl+1/2/3/,` shortcuts.
- **OpenAPI & Scalar UI**: Interactive API documentation available at `/scalar/v1`.
- **API Resilience**: Concurrency rate limiting and RFC 7807 Problem Details error responses in `QuickTools.Web`.
- **Desktop Batch Cancellation**: Support for cancelling running batch operations cleanly in `QuickTools.Desktop`.
- **Release Integrity**: Automated `SHA256SUMS.txt` checksum generation and release notes template in the GitHub Release workflow.

### Changed
- **Desktop MVVM Architecture**: Refactored WPF views to declarative XAML with `ObservableObject`, `RelayCommand`, and `AsyncRelayCommand` ViewModels.
- **Unified Neutral Zinc UI**: Replaced legacy Slate palettes across both Desktop and Web with a cohesive Neutral Zinc + Cobalt design system and natural sentence-case copy.
- **Modular React Client**: Split Web SPA into typed tab components with full Polish/English (`PL`/`EN`) localization.
- **Centralized Build Metadata**: Added `Directory.Build.props` for unified `.NET 10` versioning and assembly metadata.

### Fixed
- **Batch Filename Collisions**: Prevented duplicate output filenames from overwriting each other during batch processing.
- **WPF ComboBox Dropdown Contrast**: Fixed transparent/white system popup backgrounds and hover/selection text contrast in `Styles.xaml`.
- **PdfToolsView MVVM Wiring**: Completed command and property bindings and removed legacy code-behind duplication.

## [1.0.0] - 2026-11-08

### Added
- **Bulk Image Converter**: Multi-threaded conversion across HEIC, WebP, PNG, JPEG, BMP, TIFF, GIF, ICO, and TGA via ImageMagick.
- **Universal File Compressor**: Lossless and size-safe compression for images, PDFs, Office documents (`.docx`, `.xlsx`, `.pptx`), `.svg`, `.json`, `.xml`, and `.mp4` (FFmpeg).
- **Core PDF Utilities**: Merge, Extract Pages, Insert Blank Page, Encrypt, and Rotate Pages.
- **Dual UI Architecture**: Shared `QuickTools.Core` (.NET 10) powering both `QuickTools.Desktop` (Windows WPF single-file `.exe`) and `QuickTools.Web` (ASP.NET Core + React + Docker).
