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

<sub>~62 KB standalone <code>.exe</code> • Pure C# / .NET Framework 4.8 • Zero external dependencies</sub>

</div>

---

## ✨ Key Features

- **🔒 Authenticated AES-256-CBC + HMAC-SHA256 Encryption (`K9VT1`):**  
  Derives independent 256-bit encryption and MAC keys from your password using **PBKDF2-HMAC-SHA256** (`300,000` iterations, 16-byte random salt, 16-byte random IV) with constant-time HMAC verification before decryption.
- **🕵️ Hidden Core Storage (`%USERPROFILE%\.tresor-core`):**  
  Encrypted `.vault` containers, temporary working folders, and configuration reside inside a hidden core folder (`%USERPROFILE%\.tresor-core`), keeping your visible directories completely clean.
- **🔗 Custom Shortcuts Anywhere (`--vault "<Name>"`):**  
  Place a normal Windows shortcut (`<Name>.lnk` with custom padlock-folder icon) on your Desktop, in `Documents`, `Pictures`, or any folder using the native Windows 10/11 Explorer folder picker (`IFileOpenDialog`).
- **🪟 Automatic Lock when Explorer Closes:**  
  Double-clicking a vault shortcut prompts for your password, unlocks the folder, and opens it in Windows Explorer. As soon as you close that Explorer window (monitored via `Shell.Application`), the folder is automatically re-encrypted and wiped from the working directory.
- **🖼️ Automatic Viewer Release (`rstrtmgr.dll`):**  
  Uses the native **Windows Restart Manager API** (`RmRegisterResources` / `RmGetList`) to detect and close image/document viewers (e.g., Windows Photos, Paint, WordPad) that still hold open file handles inside the vault when locking.
- **🎨 High-DPI Modern Password Prompt & Vault Management GUI:**  
  Manage multiple vaults (`Neu erstellen`, `Öffnen`, `Sperren`, `Umbenennen`, `Passwort ändern`, `Verknüpfung setzen`, `Löschen`) with a crisp High-DPI (`SetProcessDPIAware`) interface, password visibility toggle (`👁`), and inline validation without popup spam.

---

## 🔐 Cryptographic Format (`K9VT1`)

Each `.vault` container uses an authenticated Encrypt-then-MAC binary layout:

| Offset | Size | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | `5 B` | `Magic` | ASCII header `K9VT1` |
| `5` | `16 B` | `Salt` | Cryptographically random 128-bit PBKDF2 salt (`RNGCryptoServiceProvider`) |
| `21` | `16 B` | `IV` | Cryptographically random 128-bit AES initialization vector |
| `37` | `32 B` | `HMAC` | `HMAC-SHA256(macKey, Salt \|\| IV \|\| Ciphertext)` verified in constant time |
| `69` | `N B` | `Ciphertext` | `AES-256-CBC` encrypted ZIP payload of the folder contents |

---

## 🚀 Quick Start

### Option A: Run Standalone Executable
1. Download and launch `TresorManager.exe`.
2. On first run, it initializes the hidden core directory at `%USERPROFILE%\.tresor-core`.
3. Click **Neuer Tresor**, choose a name and password, and optionally pick where to place a shortcut (`<Name>.lnk`).
4. Double-click the shortcut anytime to unlock and open your folder in Windows Explorer — simply close the Explorer window when you are done to lock and re-encrypt it automatically.

### Option B: Build from Source
Clone the repository and run the PowerShell build script (uses the built-in Windows .NET Framework 4.8 C# compiler `csc.exe`):

```powershell
git clone https://github.com/Kinimod9/TresorManager.git
cd TresorManager
.\build.ps1 -Run
```

---

## 📂 Project Structure

```text
TresorManager/
├── .github/workflows/
│   └── build.yml             # GitHub Actions CI workflow (builds dist/TresorManager.exe)
├── src/
│   ├── Program.cs            # Entry point (GUI mode & direct --vault "<Name>" shortcut watcher)
│   ├── MainForm.cs           # Main management GUI, native IFileOpenDialog picker & password dialog
│   ├── VaultConfig.cs        # Hidden .tresor-core directory & WScript.Shell shortcut management
│   ├── VaultCrypto.cs        # PBKDF2-SHA256 (300k), AES-256-CBC & HMAC-SHA256 implementation
│   └── VaultLockHelper.cs    # Windows Restart Manager (rstrtmgr.dll) & Explorer window monitor
├── build.ps1                 # Zero-dependency build script using Windows built-in csc.exe
├── vault-icon.ico            # Multi-resolution application & vault shortcut icon
└── LICENSE                   # MIT License
```

---

## 📄 License

Distributed under the [MIT License](LICENSE).
