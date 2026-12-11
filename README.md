<div align="center">

<img src="./assets/banner.svg" alt="TresorManager — AES-256 encrypted Windows folders" width="100%">

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest"><img src="./assets/badge-release.svg" alt="Release v1.0.0" width="74" height="26"></a>&nbsp;&nbsp;<img src="./assets/badge-crypto.svg" alt="AES-256 + HMAC" width="142" height="26">&nbsp;&nbsp;<a href="LICENSE"><img src="./assets/badge-license.svg" alt="MIT License" width="107" height="26"></a>
</p>

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe"><img src="./assets/btn-download.svg" alt="Download v1.0.0 (.exe)" width="214" height="38"></a><br>
  <sub><a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip">Portable (.zip)</a> · <a href="#quick-start">Quick Start</a> · <a href="https://github.com/Kinimod9/TresorManager/releases">All Releases</a> · <a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml">Build Status</a></sub>
</p>

</div>

## Key Features

| Feature | Details |
| :--- | :--- |
| **Streaming AES-256 + HMAC (`K9VT1`)** | Derives independent 256-bit encryption and MAC keys via PBKDF2-HMAC-SHA256 (`300,000` iterations, random 16 B salt & IV). Streams in 64 KB chunks with constant-time HMAC verification, atomic `File.Replace`, and Zip-Slip protection. |
| **Hidden Core & Privacy Hardening** | Stores `.vault` containers in `%USERPROFILE%\.tresor-core` (`Hidden \| NotContentIndexed` to block Windows Search). Zero-fills decrypted temp files on lock and clears Windows `Recent` & Office MRU traces. |
| **One-Click Shortcuts Anywhere** | Creates native Windows `.lnk` shortcuts (`IShellLinkW`) with custom padlock icons anywhere on Desktop, Documents, or custom folders via `--vault "<Name>"`. |
| **Auto-Lock Triggers** | Automatically re-encrypts and locks open vaults on Explorer close, `Win+L`, Standby/Sleep, configurable inactivity timeout, or Windows shutdown, with System Tray status. |
| **DPAPI RAM Protection** | Session passwords of unlocked vaults are kept encrypted in memory via Windows DPAPI (`ProtectedData`, `CurrentUser`) rather than plaintext strings. |
| **Drag & Drop + Folder Conversion** | Drag any folder onto the window to encrypt it (optional move of original to Recycle Bin) or drop an existing `.vault` file to import it. |
| **Automatic Viewer Release** | Uses the Windows Restart Manager API (`rstrtmgr.dll`) to gracefully close viewers (Photos, VLC, Paint, Media Player) holding open handles inside a vault when locking. |
| **Backup, Import & High-DPI UI** | Export/import encrypted `.vault` backups, sortable High-DPI vault list (`SetProcessDPIAware`), keyboard shortcuts (`Enter`, `F2`, `Delete`, `Ctrl+N`, `F5`), Caps Lock warning, and password strength meter. |

## Cryptographic Format (`K9VT1`)

Each `.vault` container uses an authenticated Encrypt-then-MAC binary layout:

| Offset | Size | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | `5 B` | `Magic` | ASCII header `K9VT1` |
| `5` | `16 B` | `Salt` | Cryptographically random 128-bit PBKDF2 salt |
| `21` | `16 B` | `IV` | Cryptographically random 128-bit AES initialization vector |
| `37` | `N B` | `Ciphertext` | `AES-256-CBC` (PKCS#7) encrypted ZIP payload of the folder contents |
| `37 + N` | `32 B` | `HMAC` | `HMAC-SHA256(macKey, Magic \|\| Salt \|\| IV \|\| Ciphertext)` verified in constant time before decryption |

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

## License

Licensed under the [MIT License](LICENSE).
