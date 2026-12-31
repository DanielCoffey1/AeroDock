[CmdletBinding()]
param([switch]$Preview,[switch]$NoStartup,[switch]$Uninstall,[switch]$ApplyTheme,[switch]$KeepTheme)
$ErrorActionPreference = 'Stop'
$version = '1.24.2'
$dest = Join-Path $env:LOCALAPPDATA 'AeroDock'
$exe = Join-Path $dest 'AeroDock.exe'
$installer = Join-Path $dest 'install.ps1'
$pins = Join-Path $dest 'pins.txt'
$startup = Join-Path ([Environment]::GetFolderPath('Startup')) 'AeroDock.lnk'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'AeroDock.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AeroDock'
$ps = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
$shell = New-Object -ComObject WScript.Shell
$session = (Get-Process -Id $PID).SessionId

function Get-DockProcesses {
    Get-Process -Name AeroDock -ErrorAction SilentlyContinue | Where-Object {
        $_.SessionId -eq $session -and $_.Path -eq $exe
    }
}
function Stop-InstalledDock {
    $running = @(Get-DockProcesses)
    if (!$running.Count) {return}
    # Leave the taskbar recovery process running until the main app exits.
    $main = Get-CimInstance Win32_Process -Filter "Name='AeroDock.exe'" | Where-Object {
        $_.ProcessId -in $running.Id -and $_.ExecutablePath -eq $exe -and $_.CommandLine -notmatch '--watch'
    }
    foreach ($item in $main) {
        $app = $running | Where-Object Id -eq $item.ProcessId
        if (!$app.CloseMainWindow() -or !$app.WaitForExit(2000)) {
            if (!$app.HasExited) {$app.Kill()}
        }
    }
    foreach ($app in $running) {
        if (!$app.WaitForExit(5000)) {throw 'Exit AeroDock and try again.'}
    }
}
function Set-DockLink([string]$Path, [bool]$Enabled) {
    if (!$Enabled) {
        if (Test-Path -LiteralPath $Path) {Remove-Item -LiteralPath $Path}
        return
    }
    $shortcut = $shell.CreateShortcut($Path)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $dest
    $shortcut.IconLocation = "$exe,0"
    $shortcut.Description = 'Open AeroDock'
    $shortcut.Save()
}
if ($Preview) {
    if (Get-DockProcesses) {throw 'Exit AeroDock before previewing.'}
    & "$PSScriptRoot\build.ps1"
    Start-Process -FilePath "$PSScriptRoot\bin\AeroDock.exe" -ArgumentList '--preview'
    return
}
foreach ($path in @($menu,$startup)) {
    if ((Test-Path -LiteralPath $path) -and $shell.CreateShortcut($path).TargetPath -ne $exe) {
        throw "A different app owns $path."
    }
}
if ((Test-Path $key) -and (Get-ItemProperty $key).InstallLocation -ne $dest) {
    throw 'A different AeroDock installation is registered.'
}
if ($Uninstall) {
    if (Test-Path -LiteralPath $exe) {
        $restore = Start-Process -FilePath $exe -ArgumentList '--restore-folders' -WindowStyle Hidden -PassThru -Wait
        if ($restore.ExitCode) {throw 'Unable to restore folder defaults. AeroDock has been left installed.'}
    }
    Stop-InstalledDock
    Set-DockLink $startup $false
    Set-DockLink $menu $false
    $copies = Join-Path $dest 'PinnedShortcuts'
    if ((Test-Path -LiteralPath $copies -PathType Container) -and !((Get-Item -LiteralPath $copies -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        foreach ($copy in Get-ChildItem -LiteralPath $copies -Force -File) {
            if ($copy.Name -match '^[a-f0-9]{64}\.(lnk|url|png)$' -and !($copy.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                Remove-Item -LiteralPath $copy.FullName -Force
            }
        }
        if (!(Get-ChildItem -LiteralPath $copies -Force)) {[IO.Directory]::Delete($copies)}
    }
    foreach ($path in @($exe,$pins,$installer,(Join-Path $dest 'names.idx'),(Join-Path $dest 'names.idx.tmp'),(Join-Path $dest 'quick-access.txt'),(Join-Path $dest 'transfers.dat'),(Join-Path $dest 'transfers.dat.tmp'),(Join-Path $dest 'views.txt'),(Join-Path $dest 'reveal.enabled'),(Join-Path $dest 'dialogs.enabled'),(Join-Path $dest 'redirect-folders.enabled'),(Join-Path $dest 'appearance.txt'))) {
        if (Test-Path -LiteralPath $path) {Remove-Item -LiteralPath $path}
    }
    if (Test-Path -LiteralPath $key) {Remove-Item -LiteralPath $key}
    if ((Test-Path -LiteralPath $dest) -and !(Get-ChildItem -LiteralPath $dest -Force)) {
        [IO.Directory]::Delete($dest)
    }
    Write-Host 'AeroDock removed.'
    return
}
if (![Environment]::Is64BitOperatingSystem -or [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber -lt 22621) {
    throw 'Requires Windows 11 22H2 or newer on x64.'
}
$auto = !$NoStartup -and (!(Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $startup))
# Uninstall keeps the original desktop backup. Only the app and its
# registration distinguish an upgrade or repair from a fresh installation.
$firstInstall = !(Test-Path -LiteralPath $exe) -and !(Test-Path -LiteralPath $key)
$useTheme = !$KeepTheme -and ($ApplyTheme -or $firstInstall)
# Compile before interrupting an existing installation.
& "$PSScriptRoot\build.ps1"
New-Item -ItemType Directory -Path $dest -Force | Out-Null
Stop-InstalledDock
Copy-Item -LiteralPath "$PSScriptRoot\bin\AeroDock.exe" -Destination $exe -Force

Copy-Item -LiteralPath "$PSScriptRoot\install.ps1" -Destination $installer -Force
Set-DockLink $menu $true
Set-DockLink $startup $auto
if (!(Test-Path $key)) {New-Item -Path $key -Force | Out-Null}
$metadata = @{
    DisplayName='AeroDock'
    DisplayVersion=$version
    Publisher='DanielCoffey1'
    InstallLocation=$dest
    DisplayIcon="$exe,0"
    URLInfoAbout='https://github.com/DanielCoffey1/AeroDock'
    UninstallString=('"{0}" -NoProfile -ExecutionPolicy RemoteSigned -File "{1}" -Uninstall' -f $ps,$installer)
}
foreach ($name in $metadata.Keys) {
    New-ItemProperty -Path $key -Name $name -Value $metadata[$name] -PropertyType String -Force | Out-Null
}
foreach ($name in @('NoModify','NoRepair')) {
    New-ItemProperty -Path $key -Name $name -Value 1 -PropertyType DWord -Force | Out-Null
}
if ($useTheme) {
    try {
        $theme = Start-Process -FilePath $exe -ArgumentList '--apply-twilight' -WindowStyle Hidden -PassThru -Wait
        if ($theme.ExitCode) {Write-Warning 'Twilight could not be applied. Check high contrast, slideshow and Windows personalization settings.'}
        else {
            $mode = Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -ErrorAction SilentlyContinue
            if ($mode.SystemUsesLightTheme -eq 0 -and $mode.AppsUseLightTheme -eq 0) {
                Write-Host 'Twilight applied with dark mode for Windows and apps.'
            } else {
                Write-Warning 'Twilight applied, but Windows did not confirm dark mode for both Windows and apps. Check Settings > Personalization > Colors.'
            }
            Write-Host 'Use Dock settings > Desktop theme to restore your previous desktop.'
        }
    } catch {Write-Warning "Twilight setup skipped. $($_.Exception.Message)"}
}
Start-Process -FilePath $exe -WorkingDirectory $dest
Write-Host "Installed AeroDock $version. Tap the Windows key to search. Remove it in Settings > Apps > Installed apps."
