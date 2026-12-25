$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "dist\JblQuantumAudioSwitch.exe"
if (-not (Test-Path $exe)) {
    throw "dist\JblQuantumAudioSwitch.exe fehlt. Zuerst build.bat ausfuehren."
}

$targetDir = Join-Path $env:LOCALAPPDATA "JblQuantumAudioSwitch"
New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
$targetExe = Join-Path $targetDir "JblQuantumAudioSwitch.exe"
Copy-Item $exe $targetExe -Force

$startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$shortcutPath = Join-Path $startMenu "JBL Quantum Audio.lnk"
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $targetExe
$shortcut.WorkingDirectory = $targetDir
$shortcut.Save()

Write-Host "Installiert nach $targetDir"
Start-Process $targetExe
