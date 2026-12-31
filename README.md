# ![AeroDock — a dock, launcher and file manager for Windows 11](docs/media/aerodock.png)

<p align="center">
  <a href="#install-or-update"><strong>Install</strong></a> &nbsp; · &nbsp;
  <a href="#see-it-in-action">Video demo</a> &nbsp; · &nbsp;
  <a href="#inside-aerofiles">Screenshots</a> &nbsp; · &nbsp;
  <a href="docs/guide.md">User guide</a>
</p>

**AeroDock** puts your favorite apps, folders and shortcuts on a centered dock. Tap the **Windows key** to find an app, a setting or a file. Press **Win+E** to open **AeroFiles**, the built-in file manager.

Drag a desktop shortcut onto the dock to pin it. [Game shortcuts keep their icons](docs/guide.md#drag-to-pin) across restarts. Drag pins left or right to rearrange them. The dock hides when you maximize a window or go fullscreen on the primary display.

## Install or update

**Windows 11 x64, version 22H2 or later.** Open a regular PowerShell window. You can install without admin rights, Git, Windhawk or a separate SDK.

**Fresh installs and reinstalls after uninstall** apply [Twilight](docs/media/twilight-4k.png), a 4K landscape with violet accents and dark mode for Windows and apps. Updates preserve your current theme. AeroDock keeps your original [desktop backup and restore options](docs/guide.md#twilight-desktop).

[Review the installer](get.ps1) first. Only run the command if you trust this repository. It downloads and runs the installer on your PC.

```powershell
irm https://raw.githubusercontent.com/DanielCoffey1/AeroDock/main/get.ps1 | iex
```

AeroDock starts immediately and runs at sign-in by default. Run the same command again to update and keep your pins.

> [!NOTE]
> Tap **Win → System tray** to reach the Windows tray icons, volume, network and calendar. Choose **Exit dock** to bring back the full taskbar. You can also [try a preview without installing](docs/guide.md#preview-or-install-from-local-source) or [uninstall from Windows Settings](docs/guide.md#remove).

## See it in action

Find AeroFiles from Start. Press **Space** to preview a picture, **Esc** to close the preview and **F3** to open a second pane.

<p align="center">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/icons.png">
    <img src="docs/media/walkthrough.gif" width="768" alt="AeroDock opens from the dock. Typing aero finds AeroFiles, where a landscape opens in Quick preview before two folders appear side by side.">
  </picture>
</p>

<p align="center">
  <a href="https://raw.githubusercontent.com/DanielCoffey1/AeroDock/main/docs/media/aerodock-tour.mp4"><strong>Download the full demo</strong></a> &nbsp; · &nbsp; MP4 &nbsp; · &nbsp; 19 seconds &nbsp; · &nbsp; 1.5 MB
</p>

## Inside AeroFiles

### Keep two folders in view

Open a photo folder on the left and your project on the right. Each pane has its own tabs, search and history. AeroFiles remembers the view for each folder, so Pictures can open with large thumbnails and Downloads can keep its detailed list.

[![AeroFiles in split view with landscape thumbnails on the left and project folders and documents on the right.](docs/media/split.png)](docs/media/split.png)

### Find a file and put it to work

| [![This PC showing common folders and free space on two local drives.](docs/media/pc.png)](docs/media/pc.png) | [![The AeroFiles Open picker in Paint with a filter for PNG images.](docs/media/picker.png)](docs/media/picker.png) |
| --- | --- |
| **Search local drives.** AeroDock indexes file and folder names in the background, including connected USB drives. [How search works](docs/guide.md#local-search-index) | **Open and save.** Use the optional AeroFiles picker in compatible apps. Your app handles the final confirmation. [Set up the picker](docs/guide.md#open-save-as-and-select-folder) |

Select a group of photos to [rename them together](docs/guide.md#everyday-file-management) or [create a ZIP](docs/guide.md#create-a-zip). To use a favorite picture as wallpaper, right-click it and choose **Set as desktop background**.

*The screenshots and silent demo use a sample profile and example files.*

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| <kbd>Win</kbd> | Open the launcher and start typing |
| <kbd>F5</kbd> | [Refresh installed apps](docs/guide.md#finding-newly-installed-apps) in All, Apps or Dock settings |
| <kbd>Ctrl</kbd> + <kbd>Enter</kbd> | Show a local search result in AeroFiles |
| <kbd>Win</kbd> + <kbd>E</kbd> | Open AeroFiles |
| <kbd>Ctrl</kbd> + <kbd>T</kbd> | Open a tab |
| <kbd>Space</kbd> | Preview the selected file |
| <kbd>F3</kbd> | Toggle split view |
| <kbd>F6</kbd> | Switch panes |

## Make it yours

Right-click the dock to open **Dock settings**. Adjust the icon size, spacing and background, or choose which [Windows folders and desktop icons](docs/guide.md#folder-and-desktop-defaults) open in AeroFiles. Windows Explorer stays available for unsupported locations.

[Read the user guide](docs/guide.md) · [Build from source](docs/guide.md#build-only) · [Report an issue](https://github.com/DanielCoffey1/AeroDock/issues)
