param(
    [string]$OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) "dist"),
    [string]$AssetsSource = (Join-Path (Split-Path -Parent $PSScriptRoot) "Assets")
)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = "Stop"
$src = Split-Path -Parent $MyInvocation.MyCommand.Path
$assetsOut = Join-Path $OutputDir "Assets"
$uiOut = Join-Path $assetsOut "UI"
New-Item -ItemType Directory -Path $uiOut -Force | Out-Null
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

# 1. Assets
$sameDir = $false
try { $sameDir = ((Resolve-Path $AssetsSource).Path.TrimEnd('\') -ieq (Resolve-Path $assetsOut).Path.TrimEnd('\')) } catch { }
if (-not $sameDir) {
    if (-not (Test-Path $AssetsSource)) { throw "Папка Assets не найдена: $AssetsSource. Укажите её параметром -AssetsSource." }
    Copy-Item -Path (Join-Path $AssetsSource "*") -Destination $assetsOut -Recurse -Force
}
Get-ChildItem -Path $uiOut -Filter "*.xaml" -File -ErrorAction SilentlyContinue | Remove-Item -Force
Copy-Item -Path (Join-Path $src "UI\*.xaml") -Destination $uiOut -Force

# 2. Icon (PNG-compressed ICO, 256px)
Add-Type -AssemblyName System.Drawing
$logoPath = Join-Path $assetsOut "aero-logo-a.jpg"
$bmp = New-Object System.Drawing.Bitmap 256, 256
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.DrawImage([System.Drawing.Image]::FromFile($logoPath), 0, 0, 256, 256)
$g.Dispose()
$ms = New-Object System.IO.MemoryStream
$bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
$png = $ms.ToArray()
$ms.Dispose(); $bmp.Dispose()
$icoPath = Join-Path $assetsOut "logo.ico"
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]1)
$bw.Write([Byte]0); $bw.Write([Byte]0); $bw.Write([Byte]0); $bw.Write([Byte]0)
$bw.Write([UInt16]1); $bw.Write([UInt16]32)
$bw.Write([UInt32]$png.Length); $bw.Write([UInt32]22)
$bw.Write($png)
$bw.Flush(); $bw.Close(); $fs.Close()

# 3. Compile
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$refs = @(
    "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll",
    "$fx\System.Xaml.dll", "$fx\System.dll", "$fx\System.Core.dll", "$fx\System.Data.dll",
    "$fx\System.Xml.dll", "$fx\System.Xml.Linq.dll", "$fx\System.Web.Extensions.dll",
    "$fx\System.Net.Http.dll", "$fx\System.IO.Compression.dll", "$fx\System.IO.Compression.FileSystem.dll",
    "$fx\System.Windows.Forms.dll", "$fx\System.Drawing.dll", "$fx\Microsoft.VisualBasic.dll"
)
$refArgs = @()
foreach ($r in $refs) { $refArgs += "/r:$r" }
$sources = Get-ChildItem -Path $src -Filter "*.cs" | ForEach-Object { $_.FullName }
$outExe = Join-Path $OutputDir "AeroLauncher.exe"
$cscArgs = @("/nologo", "/target:winexe", "/platform:anycpu", "/optimize+", "/debug-", "/langversion:5", "/codepage:65001",
    "/win32icon:$icoPath", "/win32manifest:$(Join-Path $src 'app.manifest')", "/out:$outExe") + $refArgs + $sources
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with code $LASTEXITCODE" }
Write-Host "Done: $outExe" -ForegroundColor Green