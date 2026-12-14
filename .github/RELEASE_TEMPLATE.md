### 📦 Installation & Verification

#### Windows Desktop (Standalone `.exe`)
1. Download `QuickTools-win-x64.exe` (or `QuickTools-win-x64.zip`) from the assets below.
2. *(Optional)* Verify file integrity against `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\QuickTools-win-x64.exe -Algorithm SHA256
   ```
3. Run `QuickTools-win-x64.exe` — no .NET Runtime installation required.

#### Self-Hosted Web (Docker)
```bash
docker pull ghcr.io/dudziak07/quicktools:latest
docker compose up -d
```

---
