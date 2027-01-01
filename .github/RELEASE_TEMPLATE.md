### 📦 Installation & Verification

#### Windows Desktop (Single-File `.exe`)

Choose the edition that fits your system:

| Edition | Files | Runtime Required | Best For |
| :--- | :--- | :--- | :--- |
| **Standalone (Recommended)** | `QuickTools-win-x64.exe` / `.zip` | **None** (includes .NET 11) | Most users — download and run immediately |
| **Framework-Dependent** | `QuickTools-win-x64-framework-dependent.exe` / `.zip` | [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) | ~5.5x smaller download if .NET 11 is already installed |

*(Optional)* Verify file integrity against `SHA256SUMS.txt`:
```powershell
Get-FileHash .\QuickTools-win-x64.exe -Algorithm SHA256
```

#### Self-Hosted Web (Docker)
```bash
docker pull ghcr.io/dudziak07/quicktools:latest
docker compose up -d
```

---
