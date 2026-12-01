# Rid's Resolution Tray - installer / updater / uninstaller
#
# Install or update (latest release from GitHub):
#   irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1 | iex
#
# With options (e.g. uninstall):
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1))) -Uninstall
#
# Options:
#   -InstallDir <path>  install folder (default: %LOCALAPPDATA%\Programs\ResolutionTray)
#   -NoStart            do not start the app after installing
#   -NoShortcut         do not create a Start menu shortcut
#   -Uninstall          remove the app, its shortcut and autostart entry (settings stay)

param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\ResolutionTray'),
    [switch]$NoStart,
    [switch]$NoShortcut,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$repo     = 'rideee/ResolutionTray'
$exeName  = 'ResolutionTray.exe'
$target   = Join-Path $InstallDir $exeName
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) "Rid's Resolution Tray.lnk"
$headers  = @{ 'User-Agent' = 'ResolutionTray-installer' }

function Stop-App([switch]$All) {
    Get-Process -Name 'ResolutionTray' -ErrorAction SilentlyContinue | Where-Object {
        $All -or ($_.Path -and ($_.Path -ieq $target))
    } | ForEach-Object {
        Write-Host "Closing running copy: $($_.Path)"
        Stop-Process -Id $_.Id -Force
        $_.WaitForExit(5000) | Out-Null
    }
}

Write-Host ''
Write-Host "Rid's Resolution Tray" -ForegroundColor Cyan

# ------------------------------------------------------------------ uninstall
if ($Uninstall) {
    # Only the copy from the install folder - a copy run from elsewhere is left alone.
    Stop-App
    $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $entry = (Get-ItemProperty $run -Name 'ResolutionTray' -ErrorAction SilentlyContinue).ResolutionTray
    if ($entry -and $entry.IndexOf($target, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        Remove-ItemProperty $run -Name 'ResolutionTray'
        Write-Host 'Removed autostart entry.'
    }
    if (Test-Path $shortcut) { Remove-Item $shortcut -Force; Write-Host 'Removed Start menu shortcut.' }
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force; Write-Host "Removed $InstallDir" }
    Write-Host ''
    Write-Host 'Uninstalled. Your settings are kept in HKCU\Software\ResolutionTray (delete that key to remove them too).' -ForegroundColor Green
    Write-Host 'Note: custom resolutions saved to the NVIDIA driver stay there - remove them in the app before uninstalling if you want them gone.'
    return
}

# ------------------------------------------------------------------ install / update
Write-Host 'Checking the latest release...'
$release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -Headers $headers
$asset = $release.assets | Where-Object { $_.name -eq $exeName } | Select-Object -First 1
if (-not $asset) { throw "The latest release ($($release.tag_name)) has no $exeName file." }
Write-Host "Latest version: $($release.tag_name)"

$tmp = Join-Path $env:TEMP ("ResolutionTray-" + [guid]::NewGuid().ToString('N') + '.exe')
Write-Host 'Downloading...'
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $tmp -Headers $headers -UseBasicParsing

# Check the SHA-256 checksum published in the release notes.
$hash = (Get-FileHash $tmp -Algorithm SHA256).Hash
if ($release.body -match ('(?m)' + [regex]::Escape($exeName) + '[^\r\n]*?([A-Fa-f0-9]{64})')) {
    if ($Matches[1].ToUpperInvariant() -ne $hash) {
        Remove-Item $tmp -Force
        throw "Checksum mismatch - the download may be corrupted. Expected $($Matches[1]), got $hash."
    }
    Write-Host 'Checksum OK.'
} else {
    Write-Host "No checksum in the release notes, skipping verification (SHA-256: $hash)." -ForegroundColor Yellow
}

# Close the running copy (all copies if we are going to start the new one).
if ($NoStart) { Stop-App } else { Stop-App -All }

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Move-Item -Path $tmp -Destination $target -Force
Unblock-File -Path $target
Write-Host "Installed to $target"

if (-not $NoShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut($shortcut)
    $lnk.TargetPath = $target
    $lnk.WorkingDirectory = $InstallDir
    $lnk.Description = "Rid's Resolution Tray"
    $lnk.Save()
    Write-Host 'Added a Start menu shortcut.'
}

if (-not $NoStart) {
    Start-Process -FilePath $target
    Write-Host ''
    Write-Host 'Done! The app is running - look for the monitor icon in the system tray (next to the clock).' -ForegroundColor Green
    Write-Host 'It starts with Windows automatically. Double-click the icon to open the window, press Win + ` for the favorites overlay.'
} else {
    Write-Host ''
    Write-Host 'Done!' -ForegroundColor Green
}
