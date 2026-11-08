# Contributing to QuickTools

Thank you for your interest in contributing to QuickTools!

## Development Setup

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (v22+) and [pnpm](https://pnpm.io/)
- Windows 10/11 (for WPF Desktop application) or Linux / macOS / Docker (for Core and Web server)

### Building the Solution
```powershell
# Restore and build all projects
dotnet build QuickTools.sln -m:12

# Run unit tests
dotnet test QuickTools.sln -m:12
```

### Running the Web Client
```powershell
cd src/QuickTools.Web/client
pnpm install
pnpm run build
```

## Commit Guidelines
We follow [Conventional Commits](https://www.conventionalcommits.org/):
- `feat(core): add WebP animated frames compression`
- `fix(pdf): handle zero-byte stream edge cases in encryption`
- `test(core): add test coverage for SVG comment stripping`
- `docs: update docker self-hosting guide in README`

## Pull Request Process
1. Fork the repo and create your feature branch from `main`.
2. Ensure `dotnet test` passes with 100% success.
3. Submit a pull request with a clear description of changes.

