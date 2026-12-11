param(
    [switch]$Run,
    [switch]$SkipTests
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
$manifestPath = Join-Path $root "app.manifest"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }

$args = @(
    "/nologo",
    "/optimize+",
    "/target:winexe",
    "/out:$outExe",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll",
    "/r:System.IO.Compression.dll",
    "/r:System.IO.Compression.FileSystem.dll",
    "/r:System.Security.dll",
    "/r:Microsoft.VisualBasic.dll",
    "/r:Microsoft.CSharp.dll"
)
if (Test-Path $icoPath) {
    $args += "/win32icon:$icoPath"
}
if (Test-Path $manifestPath) {
    $args += "/win32manifest:$manifestPath"
}
$args += $sources

Write-Host "==> Compiling TresorManager..." -ForegroundColor Cyan
& $csc @args

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "==> Successfully built: $outExe ($((Get-Item $outExe).Length) bytes)" -ForegroundColor Green

if (-not $SkipTests) {
    # Self-test of the vault format (tests\*.cs), compiled together with the app sources.
    $testDir = Join-Path $root "test-bin"
    if (-not (Test-Path $testDir)) {
        New-Item -ItemType Directory -Path $testDir | Out-Null
    }
    $testExe = Join-Path $testDir "TresorManager.Tests.exe"
    $testSources = Get-ChildItem -Path (Join-Path $root "tests") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }

    $testArgs = @(
        "/nologo",
        "/target:exe",
        "/main:TresorManager.Tests.TestRunner",
        "/out:$testExe",
        "/r:System.Windows.Forms.dll",
        "/r:System.Drawing.dll",
        "/r:System.IO.Compression.dll",
        "/r:System.IO.Compression.FileSystem.dll",
        "/r:System.Security.dll",
        "/r:Microsoft.VisualBasic.dll",
        "/r:Microsoft.CSharp.dll"
    )
    $testArgs += $sources
    $testArgs += $testSources

    Write-Host "==> Compiling self-test..." -ForegroundColor Cyan
    & $csc @testArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Self-test compilation failed with exit code $LASTEXITCODE"
    }

    Write-Host "==> Running self-test..." -ForegroundColor Cyan
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        throw "Self-test failed with exit code $LASTEXITCODE"
    }
    Write-Host "==> Self-test passed" -ForegroundColor Green
}

if ($Run) {
    Start-Process -FilePath $outExe
}
