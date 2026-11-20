param(
    [switch]$Run
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root "dist"

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# Compiler (csc.exe) not found at $csc"
}

$outExe = Join-Path $distDir "TresorManager.exe"
$icoPath = Join-Path $root "vault-icon.ico"
$sources = @(
    (Join-Path $root "src\Program.cs"),
    (Join-Path $root "src\VaultCrypto.cs"),
    (Join-Path $root "src\VaultLockHelper.cs"),
    (Join-Path $root "src\VaultConfig.cs"),
    (Join-Path $root "src\MainForm.cs")
)

$args = @(
    "/nologo",
    "/optimize+",
    "/target:winexe",
    "/out:$outExe",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll",
    "/r:System.IO.Compression.dll",
    "/r:System.IO.Compression.FileSystem.dll",
    "/r:Microsoft.CSharp.dll"
)
if (Test-Path $icoPath) {
    $args += "/win32icon:$icoPath"
}
$args += $sources

Write-Host "==> Compiling TresorManager..." -ForegroundColor Cyan
& $csc @args

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "==> Successfully built: $outExe ($((Get-Item $outExe).Length) bytes)" -ForegroundColor Green

if ($Run) {
    Start-Process -FilePath $outExe
}
