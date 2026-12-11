# Copies the built app out of the Low-integrity workspace into the per-user
# Programs folder, creates a desktop shortcut and starts it.
# Run this from a normal Explorer / PowerShell window (not from the Low-integrity
# chat terminal), otherwise %LOCALAPPDATA% and the Desktop are not writable.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'dist'
$dst = Join-Path $env:LOCALAPPDATA 'Programs\AudioSwitcher'
$exe = Join-Path $dst 'AudioSwitcher.exe'

if (-not (Test-Path (Join-Path $src 'AudioSwitcher.exe'))) {
    throw "Build output not found: $src\AudioSwitcher.exe"
}

Get-Process AudioSwitcher -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

New-Item -ItemType Directory -Force -Path $dst, (Join-Path $dst 'AudioSwitcherData') | Out-Null
Copy-Item (Join-Path $src 'AudioSwitcher.exe') $exe -Force
Unblock-File -Path $exe -ErrorAction SilentlyContinue

$srcSettings = Join-Path $src 'AudioSwitcherData\settings.json'
$dstSettings = Join-Path $dst 'AudioSwitcherData\settings.json'
if ((Test-Path $srcSettings) -and -not (Test-Path $dstSettings)) {
    Copy-Item $srcSettings $dstSettings
}

$desktop = [Environment]::GetFolderPath('Desktop')
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut((Join-Path $desktop '音频输出切换器.lnk'))
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $dst
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = '音频输出切换器'
$shortcut.Save()

Write-Host "Installed to $dst"
Start-Process -FilePath $exe
