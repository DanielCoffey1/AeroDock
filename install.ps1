[CmdletBinding()]
param([switch]$Preview,[switch]$NoStartup,[switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'AeroDock'
$exe = Join-Path $dest 'AeroDock.exe'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'AeroDock.lnk'
if (Get-Process AeroDock -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq (Get-Process -Id $PID).SessionId }) {
    throw 'Exit AeroDock from its app menu before updating, previewing or uninstalling.'
}
function Remove-DockStartup {
    if (Test-Path -LiteralPath $link) {
        $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
        if ($shortcut.TargetPath -ne $exe) {throw "An unrelated shortcut already exists at $link."}
        Remove-Item -LiteralPath $link
    }
}
if ($Uninstall) {
    Remove-DockStartup
    foreach ($name in 'AeroDock.exe','pins.txt','install.ps1') {
        $path = Join-Path $dest $name
        if (Test-Path -LiteralPath $path) {Remove-Item -LiteralPath $path}
    }
    if ((Test-Path -LiteralPath $dest) -and !(Get-ChildItem -LiteralPath $dest -Force)) {
        [IO.Directory]::Delete($dest)
    }
    return
}
if (![Environment]::Is64BitOperatingSystem -or [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber -lt 22621) {
    throw 'Requires Windows 11 22H2 or newer on x64.'
}
if ($Preview) {
    & "$PSScriptRoot\build.ps1"
    Start-Process -FilePath "$PSScriptRoot\bin\AeroDock.exe" -ArgumentList '--preview'
    return
}
& "$PSScriptRoot\build.ps1" -Destination $dest
Copy-Item -LiteralPath "$PSScriptRoot\install.ps1" -Destination $dest -Force
Remove-DockStartup
if (!$NoStartup) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $dest
    $shortcut.Save()
}
Start-Process -FilePath $exe
Write-Host "Installed in $dest. Press Ctrl+Alt+Space to open the launcher."
