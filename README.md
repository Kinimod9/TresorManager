<div align="center">

# 🔐 TresorManager

**Lightweight Windows desktop utility for creating and managing password-protected, AES-256 encrypted folders with one-click shortcuts and automatic lock-on-close when closing Windows Explorer.**

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest">
    <img src="https://img.shields.io/github/v/release/Kinimod9/TresorManager?style=flat-square&logo=github&label=Release&color=2563eb" alt="Latest Release">
  </a>
  <a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml">
    <img src="https://img.shields.io/github/actions/workflow/status/Kinimod9/TresorManager/build.yml?style=flat-square&logo=githubactions&logoColor=white&label=Build" alt="Build Status">
  </a>
  <img src="https://img.shields.io/badge/Windows-10_%2F_11-0078d4?style=flat-square&logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0id2hpdGUiPjxwYXRoIGQ9Ik0zIDNoOC41djguNUgzVjN6bTkuNSAwSDIxdjguNWgtOC41VjN6TTMgMTIuNWg4LjVWMjFIM3YtOC41em05LjUgMEgyMVYyMWgtOC41di04LjV6Ii8%2BPC9zdmc%2B" alt="Windows 10 / 11">
  <img src="https://img.shields.io/badge/Encryption-AES--256_+_HMAC--SHA256-16a34a?style=flat-square" alt="AES-256 + HMAC-SHA256">
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-eab308?style=flat-square" alt="License: MIT">
  </a>
</p>

---

### 📥 Direct Download

Ready to run — no third-party dependencies or administrator rights required.

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe">
    <img src="https://img.shields.io/badge/Download-TresorManager.exe-16a34a?style=for-the-badge&labelColor=1f2937&logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0id2hpdGUiPjxwYXRoIGQ9Ik0zIDNoOC41djguNUgzVjN6bTkuNSAwSDIxdjguNWgtOC41VjN6TTMgMTIuNWg4LjVWMjFIM3YtOC41em05LjUgMEgyMVYyMWgtOC41di04LjV6Ii8%2BPC9zdmc%2B" alt="Download TresorManager.exe" height="34">
  </a>
  &nbsp;
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip">
    <img src="https://img.shields.io/badge/Download-Portable_.zip-0284c7?style=for-the-badge&labelColor=1f2937&logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0id2hpdGUiPjxwYXRoIGQ9Ik0yMCA2aC04bC0yLTJINGMtMS4xIDAtMiAuOS0yIDJ2MTJjMCAxLjEuOSAyIDIgMmgxNmMxLjEgMCAyLS45IDItMlY4YzAtMS4xLS45LTItMi0yem0tMiA2aC0ydjJoMnYyaC0ydjJoLTJ2LTJoMnYtMmgtMnYtMmgydi0yaC0yVjhoMnYyaDJ2MnoiLz48L3N2Zz4%3D" alt="Download Portable ZIP" height="34">
  </a>
</p>

<sub>Standalone <code>.exe</code> • Pure C# / .NET Framework 4.8 • Zero external dependencies</sub>

</div>

---

## ✨ Key Features

- **🔒 Streaming AES-256-CBC + HMAC-SHA256 Encryption (`K9VT1`):**  
  Derives independent 256-bit encryption and MAC keys using **PBKDF2-HMAC-SHA256** (`300,000` iterations, 16-byte random salt, 16-byte random IV). Streams encryption, decryption, and constant-time HMAC verification in 64 KB chunks for low memory usage even on large vaults, with atomic file replacement (`File.Replace`) and Zip-Slip extraction protection.
- **🕵️ Hidden Core Storage & Privacy Hardening (`%USERPROFILE%\.tresor-core`):**  
  Encrypted `.vault` containers, temporary working folders, and configuration reside inside a hidden core folder (`FileAttributes.Hidden | FileAttributes.NotContentIndexed` to block Windows Search indexing). Upon locking, decrypted working files and temporary archives are zero-filled before deletion, and matching Windows `Recent` shortcut traces as well as Microsoft Office MRU entries (Word/Excel/PowerPoint) are automatically cleaned up.
- **🔗 Custom Shortcuts Anywhere (`--vault "<Name>"`):**  
  Place a normal Windows shortcut (`<Name>.lnk` with custom padlock-folder icon, created natively via `IShellLinkW`) on your Desktop, in `Documents`, `Pictures`, or any folder using the native Windows 10/11 Explorer folder picker (`IFileOpenDialog`).
- **🪟 Automatic Lock on Explorer Close, `Win+L`, Standby, Idle & Shutdown:**  
  Double-clicking a vault shortcut prompts for your password, unlocks the folder, opens it in Windows Explorer, and displays a System Tray indicator with completion notifications. Closing Explorer, locking Windows (`Win+L`), entering Standby/Sleep, reaching the configurable inactivity timeout, or shutting down Windows automatically re-encrypts and locks all open vaults.
- **🧠 DPAPI In-Memory Session Protection:**  
  While a vault is unlocked, the session password is encrypted in RAM using Windows DPAPI (`ProtectedData`, `DataProtectionScope.CurrentUser`) instead of remaining as a plaintext string.
- **📁 Convert Existing Folders & Drag & Drop:**  
  Drag any folder directly onto the window (or pick it in *Neuer Tresor*) to encrypt its entire contents into a new vault — with an optional toggle to move the original folder safely to the Windows Recycle Bin. Dragging a `.vault` file imports it immediately.
- **🖼️ Automatic Viewer Release (`rstrtmgr.dll`):**  
  Uses the native **Windows Restart Manager API** (`RmRegisterResources` / `RmGetList`) to gracefully close image/document viewers (e.g., Windows Photos, Media Player, VLC, Paint) that still hold open file handles inside the vault when locking.
- **💾 Encrypted Backup Export & Import + Settings (`⚙`):**  
  Export encrypted `.vault` backups directly from the toolbar or context menu, import existing `.vault` files with instant password verification, and configure auto-lock, shredding, trace cleanup, tray alerts, and Start Menu shortcuts from the built-in Settings dialog.
- **🎨 High-DPI Modern UI & Password Dialogs:**  
  Owner-drawn High-DPI (`SetProcessDPIAware`) vault list with clickable column sorting (`▲`/`▼`), status pills, right-click context menu, keyboard shortcuts (`Enter`, `F2`, `Delete`, `Ctrl+N`, `F5`), live **Caps Lock warning**, **Password Strength meter**, password visibility toggle (`👁`), and non-blocking async decryption.

---

## 🔐 Cryptographic Format (`K9VT1`)

Each `.vault` container uses an authenticated Encrypt-then-MAC binary layout:

| Offset | Size | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | `5 B` | `Magic` | ASCII header `K9VT1` |
| `5` | `16 B` | `Salt` | Cryptographically random 128-bit PBKDF2 salt |
| `21` | `16 B` | `IV` | Cryptographically random 128-bit AES initialization vector |
| `37` | `N B` | `Ciphertext` | `AES-256-CBC` (PKCS#7) encrypted ZIP payload of the folder contents |
| `37 + N` | `32 B` | `HMAC` | `HMAC-SHA256(macKey, Magic \|\| Salt \|\| IV \|\| Ciphertext)` verified in constant time before decryption |

---

## 🚀 Quick Start

### Option A: Run Standalone Executable
1. Download and launch `TresorManager.exe`.
2. On first run, it initializes the hidden core directory at `%USERPROFILE%\.tresor-core`.
3. Click **+ Neuer Tresor**, choose a name and password, and optionally pick where to place a shortcut (`<Name>.lnk`).
4. Double-click the shortcut anytime to unlock and open your folder in Windows Explorer — simply close the Explorer window when you are done to lock and re-encrypt it automatically.

### Option B: Build from Source
Clone the repository and run the PowerShell build script (uses the built-in Windows .NET Framework 4.8 C# compiler `csc.exe`):

```powershell
git clone https://github.com/Kinimod9/TresorManager.git
cd TresorManager
.\build.ps1 -Run
```

---

## 🛡️ Windows SmartScreen & Verification

Because `TresorManager.exe` is an independent open-source release without a commercial code-signing certificate, **Windows SmartScreen** may initially display an *"Unknown publisher"* prompt on first run (*More info → Run anyway*).

- The full C# source code is open and readable in [`src/`](src/) — you can inspect every line and compile your own executable locally in ~1 second via `.\build.ps1`.
- Every release ships with a `SHA256SUMS.txt` file and is also built automatically via [GitHub Actions](.github/workflows/build.yml).

---

## 📂 Project Structure

```text
TresorManager/
├── .github/workflows/
│   └── build.yml             # GitHub Actions CI workflow (builds dist/TresorManager.exe)
├── src/
│   ├── AssemblyInfo.cs       # Assembly & PE version metadata
│   ├── Program.cs            # Entry point (single-instance GUI & --vault "<Name>" tray watcher)
│   ├── MainForm.cs           # Modern High-DPI vault manager UI, drag-drop, sorting & async ops
│   ├── ModernDialogs.cs      # Styled Password (strength + Caps Lock), New Vault, Settings & Rename
│   ├── ShellLinkHelper.cs    # Native IShellLinkW / IPersistFile shortcut helper (no WScript.Shell)
│   ├── VaultConfig.cs        # Hidden .tresor-core directory, settings & shortcut management
│   ├── VaultCrypto.cs        # Streaming PBKDF2-SHA256 (300k), AES-256-CBC, HMAC-SHA256 & DPAPI
│   └── VaultLockHelper.cs    # Restart Manager (rstrtmgr.dll), Explorer monitor & MRU cleanup
├── app.manifest              # Windows 10/11 asInvoker & PerMonitorV2 DPI manifest
├── build.ps1                 # Zero-dependency build script using Windows built-in csc.exe
├── vault-icon.ico            # Multi-resolution application & vault shortcut icon
└── LICENSE                   # MIT License
```

---

## 📄 License

Distributed under the [MIT License](LICENSE).
