# Buduje ResolutionTray.exe kompilatorem C# wbudowanym w Windows (.NET Framework 4.x).
# Nie wymaga instalowania Visual Studio ani .NET SDK.
#   Uzycie:  powershell -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src'
$bin  = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

# ---- Ikona (monitor) generowana jako .ico z kilkoma rozmiarami PNG
Add-Type -AssemblyName System.Drawing
$icoPath = Join-Path $src 'app.ico'

function New-IconPng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $u = $s / 16.0
    $frame  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 32, 36, 44))
    $screen = New-Object System.Drawing.Drawing2D.LinearGradientBrush (
        (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $s, $s),
        [System.Drawing.Color]::FromArgb(255, 64, 156, 255), [System.Drawing.Color]::FromArgb(255, 20, 90, 200))
    # obudowa ekranu
    $g.FillRectangle($frame, [single](0.5*$u), [single](1.5*$u), [single](15*$u), [single](10.5*$u))
    # matryca
    $g.FillRectangle($screen, [single](1.5*$u), [single](2.5*$u), [single](13*$u), [single](8.5*$u))
    # strzalki "rozmiar" na matrycy
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([single][Math]::Max(1.0, 1.1*$u))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawLine($pen, [single](4*$u), [single](8.5*$u), [single](12*$u), [single](4.5*$u))
    $g.DrawLine($pen, [single](12*$u), [single](4.5*$u), [single](9*$u), [single](4.5*$u))
    $g.DrawLine($pen, [single](12*$u), [single](4.5*$u), [single](12*$u), [single](6.5*$u))
    $g.DrawLine($pen, [single](4*$u), [single](8.5*$u), [single](7*$u), [single](8.5*$u))
    $g.DrawLine($pen, [single](4*$u), [single](8.5*$u), [single](4*$u), [single](6.5*$u))
    # podstawka
    $g.FillRectangle($frame, [single](7*$u), [single](12*$u), [single](2*$u), [single](2*$u))
    $g.FillRectangle($frame, [single](4*$u), [single](14*$u), [single](8*$u), [single](1.2*$u))
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$pngs = @(); foreach ($s in $sizes) { $pngs += ,(New-IconPng $s) }
$fs = [System.IO.File]::Create($icoPath)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = $sizes[$i] % 256
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()

# ---- Kompilacja
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'Nie znaleziono csc.exe (.NET Framework 4.x).' }

& $csc /nologo /target:winexe /optimize+ /codepage:65001 `
    "/out:$bin\ResolutionTray.exe" `
    "/win32icon:$icoPath" `
    "/win32manifest:$src\app.manifest" `
    "/resource:$icoPath,app.ico" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Web.Extensions.dll `
    "$src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Kompilacja nie powiodla sie (kod $LASTEXITCODE)." }
Write-Host "OK -> $bin\ResolutionTray.exe"
