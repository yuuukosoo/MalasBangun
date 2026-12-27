param(
    [string]$DefaultRelayUrl = ""
)

$ErrorActionPreference = "Stop"

$csc64 = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$csc32 = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$csc = if (Test-Path $csc64) { $csc64 } elseif (Test-Path $csc32) { $csc32 } else { throw "Kompiler .NET Framework csc.exe tidak ditemukan." }

$root = Split-Path -Parent $PSScriptRoot
$distDir = Join-Path $root "dist"
if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

$buildConfigPath = Join-Path $PSScriptRoot "BuildConfig.cs"
$escapedUrl = ($DefaultRelayUrl.Trim()).Replace('\', '\\').Replace('"', '\"')
$buildConfigContent = @"
namespace MalasBangun
{
    static class BuildConfig
    {
        // Diisi otomatis oleh build.ps1 -DefaultRelayUrl "https://..."
        public const string BUILTIN_RELAY_URL = "$escapedUrl";
    }
}
"@
Set-Content -Path $buildConfigPath -Value $buildConfigContent -Encoding UTF8

$files = @(
    $buildConfigPath,
    (Join-Path $PSScriptRoot "Protocol.cs"),
    (Join-Path $PSScriptRoot "NativeHelpers.cs"),
    (Join-Path $PSScriptRoot "UiControls.cs"),
    (Join-Path $PSScriptRoot "FileTransfer.cs"),
    (Join-Path $PSScriptRoot "HelpSeekerView.cs"),
    (Join-Path $PSScriptRoot "HelperView.cs"),
    (Join-Path $PSScriptRoot "Program.cs")
)

$outExe = Join-Path $distDir "MalasBangun.exe"

Write-Host "Membangun MalasBangun.exe (All-in-One: Minta Tolong & Bantu, AnyCPU Win 7/8/10/11)..."
& $csc /nologo /target:winexe /platform:anycpu /optimize+ `
    /out:$outExe `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    $files

if ($LASTEXITCODE -ne 0) {
    throw "Kompilasi MalasBangun.exe gagal dengan kode $LASTEXITCODE"
}

$info = Get-Item $outExe
$sizeKb = [Math]::Round($info.Length / 1024, 1)

# Siapkan folder distribusi siap bagikan
$releaseDir = Join-Path $root "Distribusi-MalasBangun"
if (-not (Test-Path $releaseDir)) {
    New-Item -ItemType Directory -Path $releaseDir | Out-Null
}
$releaseExe = Join-Path $releaseDir "MalasBangun.exe"
Copy-Item -LiteralPath $outExe -Destination $releaseExe -Force

$zipPath = Join-Path $releaseDir "MalasBangun-Windows.zip"
if (Test-Path $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
$guideFile = Join-Path $releaseDir "CARA-PAKAI.txt"
$zipItems = @($releaseExe)
if (Test-Path $guideFile) { $zipItems += $guideFile }
Compress-Archive -Path $zipItems -DestinationPath $zipPath -Force

$zipSizeKb = [Math]::Round((Get-Item $zipPath).Length / 1024, 1)
Write-Host "Berhasil! Aplikasi tunggal siap pakai: $outExe ($sizeKb KB)"
Write-Host "Paket distribusi siap kirim: $releaseDir (ZIP: $zipSizeKb KB)"
