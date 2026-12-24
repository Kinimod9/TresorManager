<p align="right">
  <a href="README.md"><img src="./assets/lang-en-active.svg" alt="English" width="88" height="26"></a>&nbsp;<a href="README.de.md"><img src="./assets/lang-de.svg" alt="Deutsch" width="92" height="26"></a>
</p>

<div align="center">

<img src="./assets/banner.svg" alt="TresorManager — AES-256 encrypted Windows folders" width="100%">

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest"><img src="https://img.shields.io/github/v/release/Kinimod9/TresorManager?style=flat-square&label=release&labelColor=161b22&color=1f6feb" alt="Latest release" height="26"></a>&nbsp;&nbsp;<a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/Kinimod9/TresorManager/build.yml?branch=main&style=flat-square&label=build&labelColor=161b22" alt="Build status" height="26"></a>&nbsp;&nbsp;<img src="./assets/badge-crypto.svg" alt="AES-256 + HMAC" width="142" height="26">&nbsp;&nbsp;<a href="LICENSE"><img src="./assets/badge-license.svg" alt="MIT License" width="107" height="26"></a>
</p>

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe"><img src="./assets/btn-download.svg" alt="Download latest (.exe)" width="214" height="38"></a><br>
  <sub><a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip">Portable (.zip)</a> · <a href="#quick-start">Quick Start</a> · <a href="https://github.com/Kinimod9/TresorManager/releases">All Releases</a> · <a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml">Build Status</a></sub>
</p>

</div>

<p align="center">
  <img src="./assets/screenshot-main.png" alt="TresorManager main window (German UI)" width="760">
</p>

## Key Features

- **Encrypted vaults:** each folder is stored as one `.vault` file with AES-256 and an HMAC check, so a wrong password or a changed file is detected before anything is decrypted ([format below](#cryptographic-format-k9vt1)).
- **One-click shortcuts:** a padlock shortcut on the Desktop or anywhere else unlocks the vault and opens it in Explorer.
- **Auto-lock:** vaults lock again when you close the Explorer window, press `Win+L`, put the PC to sleep, shut down, or after an idle timeout.
- **Fewer traces:** vaults live in a hidden folder that Windows Search skips; decrypted temp files are zero-filled and Windows "Recent" / Office MRU entries are cleared on lock ([limits](#security-notes--limitations)).
- **Password kept encrypted in memory:** the session password of an open vault is protected with Windows DPAPI.
- **Drag & drop:** drop a folder onto the window to turn it into a vault, or drop a `.vault` file to import it.
- **Releases open files on lock:** viewers like Photos or VLC that still hold a file inside the vault are closed via the Windows Restart Manager.
- **Backup & import, keyboard shortcuts, password strength meter and Caps Lock warning.**

## Cryptographic Format (`K9VT1`)

Each `.vault` container uses an authenticated Encrypt-then-MAC binary layout:

| Offset | Bytes | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | `5` | `Magic` | ASCII header `K9VT1` |
| `5` | `16` | `Salt` | Cryptographically random 128-bit PBKDF2 salt |
| `21` | `16` | `IV` | Cryptographically random 128-bit AES initialization vector |
| `37` | `N` | `Ciphertext` | `AES-256-CBC` (PKCS#7) encrypted ZIP payload of the folder contents |
| `37 + N` | `32` | `HMAC` | `HMAC-SHA256(macKey, Magic \|\| Salt \|\| IV \|\| Ciphertext)` verified in constant time before decryption |

## Security Notes & Limitations

TresorManager protects vaults **while they are locked**. Please read these limits before trusting it with important data:

- **An unlocked vault is plain text on disk.** Opening a vault decrypts it into `%USERPROFILE%\.tresor-core\work\<Name>`. Any program running under your user account (including malware) can read those files while the vault is open.
- **After a crash or power loss the files stay decrypted.** If Windows or TresorManager stops before locking, the working folder remains unencrypted until you open that vault again and confirm its password; TresorManager then locks it.
- **Zero-filling is best effort, not a guaranteed wipe.** On SSDs and flash drives, wear levelling can keep old copies of overwritten data. Files larger than 64 MB are only overwritten in their first and last 32 MB. Shredding can also be turned off in the settings (`SecureShredOnLock`).
- **Windows may keep its own copies.** Thumbnail caches, the page file, hibernation files, shadow copies / restore points, and the auto-save or temp files of the programs you used inside the vault are outside TresorManager's control.
- **There is no password recovery.** The key is derived from your password alone. If you forget it, the data cannot be restored. Keep exported `.vault` backups, and remember they need the same password.
- **No external security audit.** The format and code are open for review, but they have not been audited professionally.

For strong protection of a whole device, use full-disk encryption (e.g. BitLocker) in addition to TresorManager.

## Quick Start

Standalone Windows 10/11 executable — pure C# / .NET Framework 4.8, no administrator rights or external dependencies required.

### Option A: Run Standalone Executable
*(Note: The desktop UI is currently in German.)*

1. Download and launch [`TresorManager.exe`](https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe) (or [`TresorManager-Windows-x64.zip`](https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip)).
2. On first run, it initializes the hidden core directory at `%USERPROFILE%\.tresor-core`.
3. Click **+ Neuer Tresor** *(New Vault)*, choose a name and password, and optionally place a shortcut (`<Name>.lnk`).
4. Double-click the shortcut anytime to unlock and open your folder in Windows Explorer — closing Explorer locks and re-encrypts it automatically.

### Option B: Build from Source
Clone the repository and compile locally using Windows' built-in .NET Framework 4.8 C# compiler (`csc.exe`):

```powershell
git clone https://github.com/Kinimod9/TresorManager.git
cd TresorManager
.\build.ps1 -Run
```

`build.ps1` also compiles and runs the self-test in [`tests/`](tests/) (encrypt/decrypt round trip, wrong password, tampered files, Zip-Slip, DPAPI session secret) and stops if a test fails. GitHub Actions runs the same script on every push. Use `.\build.ps1 -SkipTests` to build without it.

## Windows SmartScreen & Verification

Because `TresorManager.exe` is an independent open-source release without a commercial code-signing certificate, **Windows SmartScreen** may initially display an *"Unknown publisher"* prompt on first run (*More info → Run anyway*).

- The full C# source code is open and readable in [`src/`](src/) — you can inspect every line and compile your own executable locally via `.\build.ps1`.
- Every release ships with a `SHA256SUMS.txt` file and is also built automatically via [GitHub Actions](.github/workflows/build.yml).

## Project Structure

```text
TresorManager/
├── .github/workflows/
│   └── build.yml             # GitHub Actions CI workflow (builds dist/TresorManager.exe)
├── assets/                   # README SVG banner, badges & download button
├── src/
│   ├── AssemblyInfo.cs       # Assembly & PE version metadata
│   ├── Program.cs            # Entry point (single-instance GUI & --vault "<Name>" tray watcher)
│   ├── MainForm.cs           # Main window: fields, layout, menus, shutdown handling
│   ├── MainForm.List.cs      # Vault list: sorting, owner-drawn rows, context menu, button state
│   ├── MainForm.OpenLock.cs  # Opening, locking, lock-all and the open-vault watch timer
│   ├── MainForm.Manage.cs    # New vault, rename, shortcut, password change, backup/import, remove, drag & drop
│   ├── OpenVaultSession.cs   # State of one unlocked vault (DPAPI-protected session password)
│   ├── ModernListView.cs     # Double-buffered list view
│   ├── UiTheme.cs            # Colours, header banner, button and input styling
│   ├── ModernDialogs.cs      # Password prompt (strength meter, Caps Lock warning) and text prompt (rename)
│   ├── NewVaultDialog.cs     # "New vault" dialog
│   ├── SettingsDialog.cs     # Settings dialog
│   ├── ExplorerFolderPicker.cs # Native IFileOpenDialog folder picker
│   ├── ShellLinkHelper.cs    # Native IShellLinkW / IPersistFile shortcut helper (no WScript.Shell)
│   ├── VaultConfig.cs        # Hidden .tresor-core directory, settings & shortcut management
│   ├── VaultCrypto.cs        # Streaming PBKDF2-SHA256 (300k), AES-256-CBC, HMAC-SHA256 & DPAPI
│   └── VaultLockHelper.cs    # Restart Manager (rstrtmgr.dll), Explorer monitor & MRU cleanup
├── tests/
│   └── VaultCryptoTests.cs   # Self-test: round trip, wrong password, tampering, Zip-Slip, DPAPI secret
├── app.manifest              # Windows 10/11 asInvoker & PerMonitorV2 DPI manifest
├── build.ps1                 # Zero-dependency build script using Windows built-in csc.exe
├── vault-icon.ico            # Multi-resolution application & vault shortcut icon
└── LICENSE                   # MIT License
```

## About

Built by [Kinimod9](https://github.com/Kinimod9) with the help of **Claude** (Anthropic) and **Gemini Code Assist** (Google).

## License

Licensed under the [MIT License](LICENSE).
