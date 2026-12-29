# AeroDock

A centered Windows 11 dock and a compact, translucent app launcher. Search filters the same panel as you type. The dock shows pinned apps and open windows with running indicators. Its background resizes with the icons.

AeroDock runs separately from Explorer. It hides the primary Windows taskbar while active and restores it on exit. It requires neither Windhawk nor administrator access. It does not install or change Windhawk mods.

## Try it locally

Use x64 Windows 11 22H2 or later with the built-in .NET Framework and Windows PowerShell. Extract the ZIP, open PowerShell in the folder containing install.ps1 and run

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1 -Preview
```

Preview runs above your current taskbar without installing or changing startup. Click the blue Start icon or press **Ctrl+Alt+Space**. Type an app name, use the arrow keys and Enter to launch, or Esc to dismiss. Use **Exit dock** before installing or updating.

## Install from GitHub

Review the source before running it. This command uses Git for Windows and PowerShell, downloads a fresh copy and builds the app locally.

```powershell
$d = Join-Path $env:TEMP ([guid]::NewGuid().ToString()); git clone --depth 1 https://github.com/DanielCoffey1/AeroDock.git $d; if ($LASTEXITCODE -eq 0) { powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$d\install.ps1" }
```

For a private repository, sign into Git first. Without Git, download and extract the repository ZIP, review the files, then run `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1` in its folder. If PowerShell blocks downloaded files, check their Properties for the Unblock option after review. RemoteSigned applies only to the new PowerShell process. Follow your organization's execution policy.

Installation compiles the source under `%LOCALAPPDATA%\AeroDock`, launches it, and adds a shortcut to the current user's Startup folder. To skip startup, use `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1 -NoStartup`. The Git clone stays in the temporary folder. No network connection is needed after download.

## Customize and use

- Edit **pins.txt** in the repository before installation, one exact app display name per line. Missing apps are skipped. File Explorer also matches its Windows app ID. On a running installation edit the copy in the install folder and restart the dock. Reinstalling overwrites that copy.
- Click a running icon to focus or minimize its window. The first matching window takes the place of its pin. Some apps use different process names and may show a second icon.
- Right-click the dock to open the launcher. **Exit dock** restores the Windows taskbar. Use Ctrl+Alt+Space if available. Tap either **Windows key** to open or close AeroDock. Type immediately to search apps. Win+E, Win+A and Win+N keep their Windows functions. Ctrl+Esc opens native Start. Preview mode leaves the Windows key unchanged.
- Use `& "$env:LOCALAPPDATA\AeroDock\AeroDock.exe"` to reopen the installed app.

## Remove

Choose **Exit dock**, then run

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$env:LOCALAPPDATA\AeroDock\install.ps1" -Uninstall
```

This removes the startup shortcut, installed app, installer and local pins. Keep a copy of any pins you want. A separate AeroDock watcher restores the taskbar if the main process crashes. If both processes are ended together and the taskbar stays hidden, restart Windows Explorer from Task Manager.

## Windows key behavior

While running in installed mode, AeroDock uses a Windows keyboard hook to distinguish a single Windows key tap from a keyboard shortcut. It tracks only the held Windows key and whether a combination occurred. It does not log or transmit keystrokes. On a solo tap it sends a brief Ctrl press and releases Win to suppress the native menu. Exiting restores normal Windows key behavior. Other keyboard remappers or elevated apps may interfere.

## Scope

This is a standalone approximation of the DockLike and Down Aero appearance. It implements its own app list and app-name search using the Windows Apps folder. It does not reproduce native file or web search, tray flyouts, jump lists, power controls or taskbar previews. The primary taskbar is hidden as a whole, including its tray. Secondary taskbars are unchanged. The dock uses a topmost window and can appear over full-screen apps. Windows still manages the desktop work area. Acrylic and rounding can vary by system build and transparency settings. Window effects use Windows composition APIs including the undocumented SetWindowCompositionAttribute.

Tested on one Windows 11 x64 desktop. Try preview on each new machine, especially with multiple displays or different scaling. If migrating from Windhawk, disable the two styling mods separately when you are ready. The installer leaves them untouched.

## Build only

Run `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1` to compile into the local bin folder using the Windows .NET Framework C# compiler. No NuGet packages are needed.


