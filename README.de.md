<p align="right">
  <a href="README.md"><img src="./assets/lang-en.svg" alt="English" width="88" height="26"></a>&nbsp;<a href="README.de.md"><img src="./assets/lang-de-active.svg" alt="Deutsch" width="92" height="26"></a>
</p>

<div align="center">

<img src="./assets/banner.svg" alt="TresorManager — AES-256-verschlüsselte Windows-Ordner" width="100%">

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest"><img src="https://img.shields.io/github/v/release/Kinimod9/TresorManager?style=flat-square&label=release&labelColor=161b22&color=1f6feb" alt="Neuestes Release" height="26"></a>&nbsp;&nbsp;<a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/Kinimod9/TresorManager/build.yml?branch=main&style=flat-square&label=build&labelColor=161b22" alt="Build-Status" height="26"></a>&nbsp;&nbsp;<img src="./assets/badge-crypto.svg" alt="AES-256 + HMAC" width="142" height="26">&nbsp;&nbsp;<a href="LICENSE"><img src="./assets/badge-license.svg" alt="MIT-Lizenz" width="107" height="26"></a>
</p>

<p>
  <a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe"><img src="./assets/btn-download.svg" alt="Neueste Version herunterladen (.exe)" width="214" height="38"></a><br>
  <sub><a href="https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip">Portabel (.zip)</a> · <a href="#schnellstart">Schnellstart</a> · <a href="https://github.com/Kinimod9/TresorManager/releases">Alle Releases</a> · <a href="https://github.com/Kinimod9/TresorManager/actions/workflows/build.yml">Build-Status</a></sub>
</p>

</div>

<p align="center">
  <img src="./assets/screenshot-main.png" alt="TresorManager Hauptfenster" width="760">
</p>

## Hauptfunktionen

- **Verschlüsselte Tresore:** Jeder Ordner wird als einzelne `.vault`-Datei mit AES-256 und HMAC-Prüfung gespeichert, sodass ein falsches Passwort oder eine manipulierte Datei erkannt wird, bevor etwas entschlüsselt wird ([Format unten](#kryptografisches-format-k9vt1)).
- **Ein-Klick-Verknüpfungen:** Eine Schloss-Verknüpfung auf dem Desktop oder an einem beliebigen Ort entsperrt den Tresor und öffnet ihn im Explorer.
- **Automatisches Sperren:** Tresore werden automatisch wieder gesperrt, wenn das Explorer-Fenster geschlossen wird, bei `Win+L`, im Energiesparmodus, beim Herunterfahren oder nach einem Leerlauf-Timeout.
- **Weniger Spuren:** Tresore liegen in einem versteckten Ordner, den die Windows-Suche ignoriert; entschlüsselte temporäre Dateien werden beim Sperren mit Nullen überschrieben und Einträge in Windows „Zuletzt verwendet“ / Office-MRU bereinigt ([Einschränkungen](#sicherheitshinweise--einschränkungen)).
- **Passwort im Arbeitsspeicher verschlüsselt:** Das Sitzungspasswort eines geöffneten Tresors wird über Windows DPAPI geschützt.
- **Drag & Drop:** Ziehe einen Ordner auf das Fenster, um ihn in einen Tresor umzuwandeln, oder ziehe eine `.vault`-Datei hinein, um sie zu importieren.
- **Gibt geöffnete Dateien beim Sperren frei:** Programme wie Fotos oder VLC, die noch eine Datei im Tresor geöffnet halten, werden über den Windows Restart Manager beendet.
- **Backup & Import, Tastenkürzel, Passwortstärke-Anzeige und Feststelltasten-Warnung.**

## Kryptografisches Format (`K9VT1`)

Jeder `.vault`-Container verwendet ein authentifiziertes Encrypt-then-MAC-Binärformat:

| Offset | Bytes | Feld | Beschreibung |
| :--- | :--- | :--- | :--- |
| `0` | `5` | `Magic` | ASCII-Header `K9VT1` |
| `5` | `16` | `Salt` | Kryptografisch zufälliger 128-Bit-PBKDF2-Salt |
| `21` | `16` | `IV` | Kryptografisch zufälliger 128-Bit-AES-Initialisierungsvektor |
| `37` | `N` | `Ciphertext` | Mit `AES-256-CBC` (PKCS#7) verschlüsseltes ZIP-Archiv des Ordnerinhalts |
| `37 + N` | `32` | `HMAC` | `HMAC-SHA256(macKey, Magic \|\| Salt \|\| IV \|\| Ciphertext)`, vor dem Entschlüsseln in konstanter Zeit geprüft |

## Sicherheitshinweise & Einschränkungen

TresorManager schützt Tresore, **solange sie gesperrt sind**. Bitte lies diese Einschränkungen, bevor du dem Tool wichtige Daten anvertraust:

- **Ein entsperrter Tresor liegt im Klartext auf der Festplatte.** Beim Öffnen wird der Tresor nach `%USERPROFILE%\.tresor-core\work\<Name>` entschlüsselt. Jedes Programm unter deinem Benutzerkonto (einschließlich Schadsoftware) kann diese Dateien lesen, solange der Tresor geöffnet ist.
- **Nach einem Absturz oder Stromausfall bleiben die Dateien entschlüsselt.** Wenn Windows oder TresorManager vor dem Sperren beendet wird, bleibt der Arbeitsordner unverschlüsselt, bis du den Tresor erneut öffnest und das Passwort bestätigst; TresorManager sperrt ihn anschließend wieder.
- **Das Überschreiben mit Nullen ist Best-Effort, kein garantiertes Löschen.** Auf SSDs und Flash-Speichern kann Wear-Levelling alte Kopien überschriebener Daten behalten. Dateien über 64 MB werden nur in den ersten und letzten 32 MB überschrieben. Das Schreddern lässt sich zudem in den Einstellungen deaktivieren (`SecureShredOnLock`).
- **Windows kann eigene Kopien anlegen.** Miniaturansichten-Caches, Auslagerungsdatei, Ruhezustandsdatei, Schattenkopien / Wiederherstellungspunkte sowie Auto-Save- oder temporäre Dateien der im Tresor genutzten Programme liegen außerhalb der Kontrolle von TresorManager.
- **Es gibt keine Passwort-Wiederherstellung.** Der Schlüssel wird ausschließlich aus deinem Passwort abgeleitet. Wenn du es vergisst, lassen sich die Daten nicht wiederherstellen. Bewahre exportierte `.vault`-Backups auf und beachte, dass sie dasselbe Passwort benötigen.
- **Kein externes Sicherheitsaudit.** Format und Quellcode sind offen einsehbar, wurden jedoch nicht professionell auditiert.

Für einen umfassenden Schutz des gesamten Geräts empfiehlt sich zusätzlich zu TresorManager eine Vollverschlüsselung (z. B. BitLocker).

## Schnellstart

Eigenständige Windows-10/11-Anwendung — reines C# / .NET Framework 4.8, keine Administratorrechte und keine externen Abhängigkeiten erforderlich.

### Option A: Eigenständige Anwendung ausführen
*(Die Desktop-Oberfläche ist auf Deutsch.)*

1. Lade [`TresorManager.exe`](https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager.exe) (oder [`TresorManager-Windows-x64.zip`](https://github.com/Kinimod9/TresorManager/releases/latest/download/TresorManager-Windows-x64.zip)) herunter und starte die Datei.
2. Beim ersten Start wird das versteckte Kernverzeichnis unter `%USERPROFILE%\.tresor-core` angelegt.
3. Klicke auf **+ Neuer Tresor**, wähle Namen und Passwort und erstelle optional eine Verknüpfung (`<Name>.lnk`).
4. Doppelklicke jederzeit auf die Verknüpfung, um deinen Ordner zu entsperren und im Windows-Explorer zu öffnen — beim Schließen des Explorers wird er automatisch wieder gesperrt und verschlüsselt.

### Option B: Aus dem Quellcode kompilieren
Klone das Repository und kompiliere lokal mit dem in Windows integrierten C#-Compiler für .NET Framework 4.8 (`csc.exe`):

```powershell
git clone https://github.com/Kinimod9/TresorManager.git
cd TresorManager
.\build.ps1 -Run
```

`build.ps1` kompiliert und startet außerdem den Selbsttest in [`tests/`](tests/) (Ver-/Entschlüsselungs-Roundtrip, falsches Passwort, manipulierte Dateien, Zip-Slip, DPAPI-Sitzungsgeheimnis) und bricht ab, falls ein Test fehlschlägt. GitHub Actions führt bei jedem Push dasselbe Skript aus. Mit `.\build.ps1 -SkipTests` wird ohne Tests gebaut.

## Windows SmartScreen & Verifizierung

Da `TresorManager.exe` ein unabhängiges Open-Source-Release ohne kommerzielles Code-Signing-Zertifikat ist, kann **Windows SmartScreen** beim ersten Start eine Warnung (*„Unbekannter Herausgeber“*) anzeigen (*Weitere Informationen → Trotzdem ausführen*).

- Der vollständige C#-Quellcode ist offen in [`src/`](src/) einsehbar — du kannst jede Zeile prüfen und dir die Anwendung lokal über `.\build.ps1` selbst kompilieren.
- Jedes Release enthält eine `SHA256SUMS.txt`-Datei und wird automatisch über [GitHub Actions](.github/workflows/build.yml) erstellt.

## Projektstruktur

```text
TresorManager/
├── .github/workflows/
│   └── build.yml             # GitHub Actions CI-Workflow (baut dist/TresorManager.exe)
├── assets/                   # README-SVG-Banner, Badges & Download-Button
├── src/
│   ├── AssemblyInfo.cs       # Assembly- & PE-Versionsmetadaten
│   ├── Program.cs            # Einstiegspunkt (Single-Instance-GUI & --vault "<Name>" Tray-Watcher)
│   ├── MainForm.cs           # Hauptfenster: Felder, Layout, Menüs, Shutdown-Handling
│   ├── MainForm.List.cs      # Tresorliste: Sortierung, Owner-Drawn-Zeilen, Kontextmenü, Button-Status
│   ├── MainForm.OpenLock.cs  # Öffnen, Sperren, Alle sperren und Überwachungs-Timer für offene Tresore
│   ├── MainForm.Manage.cs    # Neuer Tresor, Umbenennen, Verknüpfung, Passwortänderung, Backup/Import, Entfernen, Drag & Drop
│   ├── OpenVaultSession.cs   # Zustand eines geöffneten Tresors (DPAPI-geschütztes Sitzungspasswort)
│   ├── ModernListView.cs     # Double-buffered ListView
│   ├── UiTheme.cs            # Farben, Header-Banner, Button- und Eingabe-Styling
│   ├── ModernDialogs.cs      # Passwort-Dialog (Stärke-Anzeige, Feststelltasten-Warnung) und Text-Dialog (Umbenennen)
│   ├── NewVaultDialog.cs     # Dialog „Neuer Tresor“
│   ├── SettingsDialog.cs     # Einstellungs-Dialog
│   ├── ExplorerFolderPicker.cs # Nativer IFileOpenDialog-Ordnerauswahldialog
│   ├── ShellLinkHelper.cs    # Nativer IShellLinkW- / IPersistFile-Verknüpfungshelfer (ohne WScript.Shell)
│   ├── VaultConfig.cs        # Verstecktes .tresor-core-Verzeichnis, Einstellungen & Verknüpfungsverwaltung
│   ├── VaultCrypto.cs        # Streaming-PBKDF2-SHA256 (300k), AES-256-CBC, HMAC-SHA256 & DPAPI
│   └── VaultLockHelper.cs    # Restart Manager (rstrtmgr.dll), Explorer-Überwachung & MRU-Bereinigung
├── tests/
│   └── VaultCryptoTests.cs   # Selbsttest: Roundtrip, falsches Passwort, Manipulation, Zip-Slip, DPAPI-Geheimnis
├── app.manifest              # Windows-10/11-asInvoker- & PerMonitorV2-DPI-Manifest
├── build.ps1                 # Build-Skript ohne Abhängigkeiten über das Windows-eigene csc.exe
├── vault-icon.ico            # Anwendungs- & Tresor-Verknüpfungsicon in mehreren Auflösungen
└── LICENSE                   # MIT-Lizenz
```

## Über das Projekt

Entwickelt von [Kinimod9](https://github.com/Kinimod9) mit Unterstützung von **Claude** (Anthropic) und **Gemini Code Assist** (Google).

## Lizenz

Veröffentlicht unter der [MIT-Lizenz](LICENSE).
