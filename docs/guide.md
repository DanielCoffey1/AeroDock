# AeroDock user guide

[← Back to AeroDock](../README.md) · [Video demo](../README.md#see-it-in-action) · [Keyboard shortcuts](../README.md#keyboard-shortcuts)

| I want to… | Go to |
| --- | --- |
| Set up AeroDock | [Install or update](#install-or-update) · [Preview](#preview-or-install-from-local-source) · [Remove](#remove) |
| Customize the dock | [Twilight desktop](#twilight-desktop) · [System tray](#system-tray) · [Settings and pins](#customize-and-use) · [Drag to pin](#drag-to-pin) · [Windows key](#windows-key-behavior) |
| Use the launcher | [Search and power](#search-and-power) · [Local search index](#local-search-index) |
| Browse folders | [AeroFiles](#aerofiles) · [Views and previews](#views-and-previews) · [Quick Access](#quick-access) |
| Work with files | [File management](#everyday-file-management) · [Transfers](#transfers-and-history) · [Search contents](#search-document-contents) · [ZIP](#create-a-zip) · [Extract](#browse-and-extract-archives) |
| Connect other apps | [Open and Save As](#open-save-as-and-select-folder) · [Folder defaults](#folder-and-desktop-defaults) · [Show in folder](#show-in-folder) |
| Check compatibility | [Taskbar and display behavior](#compatibility-and-troubleshooting) · [Windows integration](#windows-integration) |
| Work with the source | [Build](#build-only) · [Publish an update](#publishing-updates) |

## Install or update

A fresh install applies the [Twilight desktop](#twilight-desktop), including dark mode for Windows and apps. Uninstalling and reinstalling applies Twilight again. Running the installer over an existing copy keeps your Windows personalization.

On x64 Windows 11 22H2 or later, open a normal PowerShell window and paste this one line. No Git, Windhawk, SDK or administrator access required.

```powershell
irm https://raw.githubusercontent.com/DanielCoffey1/AeroDock/main/get.ps1 | iex
```

This runs [get.ps1](../get.ps1) from this repository. Review it first and run it only if you trust this repository. It downloads the build files from a specific commit, checks their SHA-256 hashes and compiles the app with the Windows .NET Framework compiler. The checks protect against mismatched files. They do not authenticate the initial script. Managed computers may restrict scripts or app installation.

AeroDock opens immediately and appears in **Start** and **Settings → Apps → Installed apps**. It runs at sign-in by default. Run the command again to install the published version over an existing copy. Updates restart the app and preserve your pins and startup shortcut preference.

## Preview or install from local source

Extract the [repository ZIP](https://github.com/DanielCoffey1/AeroDock/archive/refs/heads/main.zip) and open PowerShell in its folder. Review downloaded files first. Windows may require you to unblock trusted downloaded files in Properties, subject to your organization's policy.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1 -Preview
```

Preview runs above the current taskbar without installation. Click the lavender Start icon or press **Ctrl+Alt+Space**. Choose **Exit dock** before installing. Omit `-Preview` to install, or replace it with `-NoStartup` to skip automatic startup. RemoteSigned applies only to the new PowerShell process.

## Twilight desktop

[![Twilight at 4K, with a peach sun setting over a violet mountain lake](media/twilight-4k.png)](media/twilight-4k.png)

The installer draws a 3840 × 2160 landscape using the same artwork style as the launcher and AeroFiles. It fills one screen or spans multiple active displays, sets Windows and apps to dark mode and applies a violet accent. High contrast, active slideshows and Windows policies can prevent setup. Live wallpaper apps may cover the Windows background.

Change your wallpaper or colors in Windows whenever you like. Signing in, opening AeroDock and installing updates leave your changes alone. Preview mode also leaves your desktop alone.

- **Skip Twilight** on a new install or reinstall by running the local installer with `-KeepTheme`.
- **Apply it later** from **Dock settings → Desktop theme → Apply Twilight**.
- **Go back** with **Dock settings → Desktop theme → Restore previous desktop**. This restores the original wallpaper, positioning, colors and light or dark mode. Reinstalling keeps that first backup.

AeroDock keeps the generated wallpaper and the original desktop backup in `%LOCALAPPDATA%\AeroDock\Twilight`. They stay on this PC. To return to your old desktop before uninstalling, restore it first. Uninstall leaves these files intact so Windows can continue to display your wallpaper.

## Remove

Go to **Settings → Apps → Installed apps**, find **AeroDock**, select **… → Uninstall** and confirm. The uninstaller closes the dock, restores the taskbar, and removes its shortcuts, program files, the local index and local pins. To back up your pins, copy `pins.txt` and the `PinnedShortcuts` folder from `%LOCALAPPDATA%\AeroDock` before uninstalling.

To remove it from PowerShell instead, run

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$env:LOCALAPPDATA\AeroDock\install.ps1" -Uninstall
```

## The dock and launcher

AeroDock combines a centered Windows 11 dock with a translucent launcher for apps, settings, files and folders. The launcher and AeroFiles share a twilight theme, with an illustrated sidebar and lavender selection highlights. The launcher shows up to six of your own dock pins above the app list. Type to filter results, or pick a category on the left. Use the controls at the bottom for Dock settings, Windows settings, Exit dock and Power. The dock shows pinned apps and open windows with running indicators. Its background resizes with the icons.

AeroDock runs separately from Explorer. It hides the primary Windows taskbar while active and restores it on exit. It requires neither Windhawk nor administrator access. It does not install or change Windhawk mods.

## System tray

Tap the **Windows key** and choose **System tray** below **Folders**. The clock shows the local time. Hover for the date. The real Windows notification area appears at the lower right with your usual tray icons, hidden icons arrow, network, sound and calendar. Right-click an app icon to use its own menu.

Click away, press **Esc** or reopen the launcher to dismiss it. The tray also hides after 15 seconds away from the controls. On Windows layouts where the corner cannot be isolated, the full taskbar appears temporarily. **Win+A** and **Win+N** still work. The tray button is disabled in preview because the taskbar is already visible.

## Customize and use

**Drag an app icon left or right** to move it. Pinned apps keep their relative order after restart. Unpinned windows can move without becoming pinned, and their positions last while they stay open in this session. Start stays on the left. Release outside the dock to cancel.

**Right-click an app** and select **Pin to dock** or **Unpin from dock**. Unpinning keeps the app open. If a window has no identifiable launcher, **Choose app to pin** opens the app picker. Some standalone programs are pinned by their local executable path and open without command-line arguments.

Right-click Start or the dock background for settings, or choose **Dock settings** from an app’s menu or the launcher. You can also press **Ctrl+,** while the launcher is open.

- Search under **Find apps**, then select **Pin**. Use the arrows to reorder pinned apps, or **Unpin** to remove one. Unpinned running windows remain visible until closed unless you turn off **Show unpinned running apps**.
- Adjust icon size, spacing and background darkness. Changes apply and save immediately. **Reset** restores appearance defaults and leaves pins alone.
- On first launch, AeroDock reads the current Windows user's taskbar shortcuts and matches available Store apps. Import is best effort because Windows stores pin data differently across versions. Missing or unrecognized apps can be added from **Find apps**.
- Updates keep existing AeroDock pins. To replace them, select **Import Windows pins** and review the proposed list. This is a one-time copy. AeroDock does not change the Windows taskbar pin list or sync later changes automatically.
- Launch AeroDock from Windows Start. Type to search, use the arrow keys and Enter to launch, or Esc to dismiss.
- Click a running icon to focus or minimize its window. The first matching window takes the place of its pin. Some apps use different process names and may show a second icon.
- Click the lavender Start icon to open the launcher. **Exit dock** restores the Windows taskbar. Use Ctrl+Alt+Space if available. Tap either **Windows key** to open or close AeroDock. Type immediately to search apps. Win+E opens AeroFiles. Win+A and Win+N keep their Windows functions. Ctrl+Esc opens native Start. Preview mode leaves the Windows key unchanged.
- Use `& "$env:LOCALAPPDATA\AeroDock\AeroDock.exe"` to reopen the installed app.

## Drag to pin

Drag one or more local files, folders, executables or shortcut files (**.lnk** or **.url**) from the desktop, Windows File Explorer or AeroFiles onto the dock. Drop near the desired position. If Windows File Explorer is maximized and the dock is hidden, restore its window first. AeroFiles shows the dock during a drag.

**Desktop shortcuts and Steam games.** Drag a `.lnk` or `.url` shortcut onto the dock. AeroDock saves the icon and a local copy of the shortcut in `%LOCALAPPDATA%\AeroDock\PinnedShortcuts`. When you click the pin, AeroDock opens the original shortcut if it’s available. If you move or remove the original, AeroDock can use the saved copy. The game or app still needs to be installed. Only pin shortcuts you trust.

Existing pins gain a saved copy at startup if the original shortcut is still available. If an old shortcut was already missing, unpin it and drag a fresh shortcut onto the dock. Unpinning removes the saved copy and icon while leaving the original alone.

**Files, folders and executables.** These pins point to the original path. If you move an item, unpin it and drag it back from the new location. AeroDock keeps your pins on this PC.

## Windows key behavior

While running in installed mode, AeroDock uses a Windows keyboard hook to distinguish a single Windows key tap from a keyboard shortcut. It recognizes Win+E for AeroFiles and passes other combinations through. It does not log or transmit keystrokes. On a solo tap it sends a brief Ctrl press and releases Win to suppress the native menu. Exiting restores normal Windows key behavior. Other keyboard remappers or elevated apps may interfere.

## Search and power

Press the **Windows key** and type a name. Search for **This PC** or **Recycle Bin** to open those tabs directly in AeroFiles. When AeroFiles is the default folder handler, searching for **File Explorer** or **Explorer** puts AeroFiles first. **All** includes local files and folders after two characters. Choose **Files** or **Folders** to start with one character. Use **Ctrl+Tab** to cycle through filters and **↑/↓** to select a result.

- **Enter** opens an app, setting, folder or common document. **Ctrl+Enter** or the button on a file or folder row shows the selected item in AeroFiles.
- Programs, scripts and unrecognized file types found as files are shown in AeroFiles. Installed app results still launch normally.

A gear icon and **Settings** label identify pages that open directly in the Settings app. Try **Wi-Fi**, **volume**, **screen resolution**, **add or remove programs**, or **Windows Update**.

Search uses a built-in English catalog of 83 [Windows Settings destinations](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings). Availability varies by hardware, Windows version and policy. Searching never initiates a PC power action.

Select the **power icon** at the bottom right of the launcher for **Lock**, **Sleep**, **Sign out**, **Restart**, or **Shut down**. Confirm your choice or select **Cancel**. Save work before signing out, restarting or shutting down. AeroDock does not force apps to close. Sleep depends on PC support. In preview mode you can inspect the prompts but cannot execute the actions. **Exit dock** closes only AeroDock.

### Finding newly installed apps

AeroDock watches your personal and shared Start menus for shortcut changes. It refreshes **All**, **Apps** and **Dock settings → Find apps** in the background, even with a search open. For apps that register without a shortcut, it checks the Windows Apps folder every 30 seconds while the launcher or settings are open and every five minutes otherwise.

Press **F5** in **All**, **Apps** or **Dock settings** to check immediately. If an app is still missing, press **Win+R**, enter `shell:AppsFolder` and check whether Windows lists it. A downloaded installer by itself does not register an app. For portable apps, drag the executable or shortcut onto the dock. **Rebuild index** refreshes file and folder names separately.

### Local search index

- AeroDock builds its own index of file and folder names on ready local drive letters, including connected USB drives. It skips network drives, unreadable locations, system-marked items and reparse points such as junctions and some cloud placeholders. Hidden files can appear.
- The first background scan can take time. Results appear as it progresses. Searches match names in memory and show up to 60 local results. AeroDock watches for changes, checks for drive connections every few seconds and refreshes at startup and every six hours. Changes can take longer on drives without notifications, which trigger a refresh every ten minutes. Choose **Dock settings → Rebuild index** for a fresh scan. Previous matches may remain visible during a refresh.
- The cache at `%LOCALAPPDATA%\AeroDock\names.idx` contains names, paths, file or folder flags and drive identifiers. Windows encrypts it for your account. It stays on this PC and is refreshed after a scan and periodically as names change. Preview mode keeps the index in memory only. AeroDock does not index file contents or save your searches.

## AeroFiles

AeroFiles is the tabbed file manager included with AeroDock. Open **AeroFiles** from the launcher, the folder pin or **Win+E**. When importing Windows pins, the File Explorer slot opens AeroFiles. You can pin Windows File Explorer separately in Dock settings. AeroFiles shares the AeroDock process and filename index. Closing its window leaves the dock and active transfers running.

A new window starts on **This PC**. Choose a folder or drive, or enter a search and press Enter. Opening a folder or revealing a file from another app still goes directly to that location. The mountain icon identifies AeroFiles on the dock. The illustrated sidebar uses built-in vector artwork.

Use **New** for folders and text documents. The toolbar shows **Bulk rename** for multiple selections and **Extract ZIP** for a ZIP file when there is room. On narrower screens, look in **…** or right-click the selection for the same actions. Use **Transfers** in the title bar to check progress or undo an operation.

### Navigation and tabs

- Use the sidebar to browse common folders and drives. **Ctrl+L** focuses the path bar, **Alt+Left/Right** goes back or forward, **Alt+Up** goes up a level and **F5** reloads the folder. Select a column heading to sort. Directory listings load in the background and the grid reuses rows as you scroll.
- **Ctrl+T** opens a Home tab, **Ctrl+Tab** switches tabs and **Ctrl+W** closes one. Right-click a folder to open it in a new tab.
- **Ctrl+F** searches the shared index across local drives. Right-click a result to show its containing folder. **Esc** clears the search. During indexing, results may be incomplete.

### Views and previews

[![AeroFiles showing a folder of landscape pictures in a large icon layout.](media/icons.png)](media/icons.png)

- Choose **View** in either pane or hold **Ctrl** and scroll over the files to change layouts. AeroFiles remembers your choice for each folder on this PC. Reopening the folder in either pane or another tab restores its layout. Uncustomized folders use the previous pane default (Details on a new install). Changing the view during a search only affects search results in that tab. Folder preferences use local path hashes in `views.txt`. Moving or renaming a folder gives it a new path, so select the layout again there.
- **Ctrl+Shift+1** through **Ctrl+Shift+4** select Extra large, Large, Medium and Small icons respectively. **Ctrl+Shift+5** selects a compact List. **Ctrl+Shift+6** returns to Details with sortable columns. Hover over a tile to see its full path.
- Press **F3** or choose **Split** to browse two folders side by side. Each pane has its own tabs, history and search. Click a pane or press **F6** to switch. Drag the divider to resize. Right-click **Home** for locations in compact view. Drag files into the other pane to copy them after confirmation. Choose **Split** again to close the right pane.
- Visible media rows load thumbnails in the background. Select a file and press **Space** or choose **Preview**. Press **Space** or **Esc** to close. Images and media use Windows thumbnail providers, so formats such as PDF and video may only show a still or file details. Text previews show up to 32,768 characters. Offline placeholders, network paths and unsupported formats fall back to icons or details.
- Right-click a single picture and choose **Set as desktop background**. The same action is available under **…** or in **Quick preview** (Space). Windows applies the picture to all monitors using your existing fit setting. This changes the desktop wallpaper and leaves the source file and lock screen alone. JPEG, PNG, BMP, GIF and TIFF are supported. Other formats, including WebP, HEIC and AVIF, depend on installed Windows codecs. Animated images use a still frame.

### Quick Access

Use **+** beside **Quick access** in the left sidebar to enter a name and path or browse for a folder. You can also right-click a folder in the file list and choose **Pin to Quick Access**. Right-click a sidebar shortcut to edit its name or target, move it up or down, or remove it. These actions leave the underlying folders untouched. Drive entries are automatic. In split view, close the second pane to edit the sidebar.

### Everyday file management

- Click a folder in the address bar to go there. Ctrl+click opens a new tab. The arrow menu has **Copy folder path** and the last 12 locations from this session. Mouse side buttons navigate back and forward.
- Right-click a tab to duplicate it, open its path in the other pane or close other tabs. Middle-click closes a tab. **Ctrl+Shift+T** restores the last closed tab in that pane.
- Open **Search options** with the funnel or **Ctrl+Shift+F**. Search the local index (top 60) or walk the current local folder tree (first 500). Choose files, folders or both, and enter an extension such as `pdf` or `tar.gz`. Type `*` for all matching names. Tree search skips linked and system folders. Press **F5** to refresh. Filters stay active in that pane until reset.
- **View → Sort by** works in icon, list and details layouts. Use **View** to toggle hidden entries in folder listings. System entries remain excluded. **Details pane** or **Alt+Shift+D** shows selection information. Selected sizes exclude folder contents and items without known sizes.
- The sidebar shows free space on local disks and shortcuts for mapped drives. **Recycle Bin** opens a themed tab with filtering, sortable deleted items, original folders, dates, multi-select restore, permanent deletion and Empty Recycle Bin. Right-click for properties. F5 refreshes the list. Windows handles recovery and may show confirmation or conflict dialogs. Empty applies to every drive even when filtering. Mapped drives are excluded from automatic indexing.
- Right-click one item for **Properties** (**Alt+Enter**) or use **More actions** for **Copy full path** (**Ctrl+Shift+C**) and **Open with**. Split view adds **Copy to other pane** and **Move to other pane**. Dropping onto a folder copies into that folder after confirmation.
- Select multiple items in one folder and click **Bulk rename**, right-click the selection or press **F2**. Preview numbered names in display order, case-sensitive find and replace, prefixes or suffixes before applying. Case-only renames are unsupported. File extensions are retained. A conflict stops the batch, and a failed rename triggers an attempt to restore earlier names.
- Use **Ctrl+C/X/V** to copy, cut and paste. Dragging files from Explorer onto the list offers to copy them to the displayed folder. **Ctrl+Shift+N** creates a folder. **F2** renames one item. **Delete** asks for confirmation. Windows may permanently delete items where recycling is unavailable. Let transfers finish before exiting or updating AeroDock.
- **… → Open in Windows Explorer** opens Windows File Explorer for the current location or selection. Use it for shell extensions, very long paths or advanced operations. Folder routing is optional. Win+E returns to Windows when AeroDock exits.

### Transfers and history

**Transfers** shows pending copies and moves. Pause stops the next job from starting. Use the Windows progress dialog to cancel the current transfer. AeroFiles encrypts pending paths for your Windows account in `%LOCALAPPDATA%\AeroDock\transfers.dat`. When you reopen AeroFiles, inspect saved jobs and choose **Resume**. An interrupted job is flagged for review. Check both folders and remove that queue entry before retrying. A partially transferred file does not automatically resume mid-file.

**Ctrl+Z** and **Ctrl+Y** request confirmation before undoing or redoing a verified copy, move, rename, or creation of a still-empty file or folder. History lasts for this session and holds up to 20 verified operations. Verification is limited to ordinary local fixed-drive items, up to 512 entries and 64 MiB per operation. A conflict, changed contents, links, alternate streams or other unsupported cases can prevent recording or replaying a change. Undoing a copy removes its verified copies. Windows may permanently remove files when recycling is unavailable. Deletions, archive operations and actions performed in the native shell have no AeroFiles undo. For recoverable deletions use **Recycle Bin → Restore**.

### Search document contents

Press **Ctrl+Shift+F**, enable **Search document contents**, choose a scope, and apply. Enter 2–200 characters and up to 12 words. **All local drives** relies on Windows Search and installed content filters. AeroFiles considers up to 500 indexed candidates and displays up to 100 hits. **This folder and subfolders** reads local text, code and supported Office documents (DOCX, XLSX, PPTX) on demand. It skips offline and linked paths. Each scan has limits of 30,000 listings, 512 documents, 64 MiB of input and 100 matches. Text files over 2 MiB and Office files over 8 MiB are skipped. Office XML is bounded. Content queries are cancellable and do not add document text to the AeroDock index. Use **F5** to refresh.

### Create a ZIP

Select files and folders together with **Ctrl+click** or **Shift+click**, or use **Ctrl+A** for everything in the current listing. Right-click a selected item and choose **Compress to ZIP…**. Edit the name, optionally choose **Browse** for another destination, then select **Create ZIP**. The archive is selected when finished.

AeroFiles includes nested files and empty folders. Originals stay in place. Existing archives are never overwritten. Choose a destination outside the selected folders. If selected items from different locations have the same name, the ZIP adds a number to distinguish them. Symbolic links, junctions and cloud placeholders are not followed. An unavailable item stops the operation so the ZIP is not silently incomplete.

### Browse and extract archives

Open an archive in AeroFiles or choose **Browse archive** to navigate folders without launching their contents. Extract selected members or the full archive into a new sibling folder. ZIP uses .NET. 7z, TAR, compressed TAR and RAR depend on available Windows archive codecs. RAR support is unverified. Password-protected archives, links and some special entries are unsupported.

Select one ZIP file and click **Extract ZIP** in the toolbar or right-click menu. Confirm the destination to extract into a new folder beside the archive. If a folder with that name exists, AeroFiles adds a number. The new folder opens on completion. Keep AeroDock running during extraction. Use a dedicated archive tool for password-protected ZIPs, unsupported compression methods, long paths, or archives exceeding 100,000 entries or 32 GiB expanded.

## Windows and other apps

### Windows integration

- **This PC** shows folders, drives and free space in an AeroFiles tab. Choose **Devices** to open the Windows device browser. Connect and unlock a phone, enable file transfer on it and open it under This PC. What appears depends on the installed device driver and device permissions.
- Configured OneDrive folders and detected local sync roots appear under **Cloud**. The details pane and wide Details view show availability when Windows reports it. Right-click a selection and open **More actions** for **Cloud provider actions** or **Windows actions** (**Shift+F10**) for provider commands. Sync is performed by the installed provider. Menu commands and availability flags vary.
- **Windows actions** selects items from one directory in the native view and requests the Windows context menu. Right-click in that window if the menu does not appear. The shell runs in a separate AeroDock process on demand. Extensions that require the full Explorer process may still need **… → Open in Windows Explorer**.
- **Permissions** shows owner, inheritance and access rules. **Windows Security** opens the Windows properties editor for permission changes and advanced security settings. Access rules are not an effective-access calculation. Windows enforces privileges.

### Open, Save As and Select Folder

In **Dock settings**, turn on **Use AeroFiles for compatible Open, Save As and folder dialogs**. This is a per-user preference. AeroDock checks the active window when it changes. It recognizes standard Windows desktop file dialogs with an editable name field. The picker opens over the app's dialog. Choose a file or folder, or enter the save name. Select **Continue**, then confirm **Open**, **Select Folder** or **Save** in your app. The app still controls file types, permissions, and overwrite prompts. **Use original dialog** or **Esc** returns to its own controls without sending a path.

[![AeroFiles offering an image selection in a compatible Open dialog.](media/picker.png)](media/picker.png)

- **Ctrl+L** edits the location. **Ctrl+F** filters the current folder. **Alt+Left** goes back and **Alt+Up** goes up a folder. Use **Ctrl+Shift+N** to create a folder when choosing a destination.
- Use **Ctrl** or **Shift** to select multiple files in one folder when the dialog supports it. The picker uses the current type filter when available. Change the actual output format in the app. Older dialogs and virtual or remote locations may start at Home. You can type a path yourself.
- **Ctrl+Alt+O** opens the picker manually, even if automatic handling is off. If the active app has a custom dialog, use **Copy path** and paste with **Ctrl+V** where the app accepts a path. This shortcut is available when another app hasn't already claimed it.
- Protected, elevated, custom, sandboxed, non-English and cloud pickers can be incompatible. AeroFiles leaves the app's dialog available. The automatic feature works only while AeroDock runs. It uses Windows UI Automation for the handoff and does not replace system files.
- Inside AeroFiles, **Browse** uses the same folder picker for Quick Access shortcuts and the destination of a new ZIP. Archives opened from dock pins or local Start search results use the AeroFiles archive viewer.

### Folder and desktop defaults

In AeroDock Settings, enable **Open Windows folders and drives in AeroFiles by default** to route normal shell folder opens to AeroFiles for this account. External folders reuse a matching tab or open in a new one. Opening a folder after exiting AeroDock starts AeroDock again. Clear the box to restore previous defaults. Uninstall also restores them. If needed, run `& "$env:LOCALAPPDATA\AeroDock\AeroDock.exe" --restore-folders` in PowerShell. Explorer remains installed. Other virtual locations, incompatible file pickers, navigation inside Explorer and programs requesting Explorer directly can still use Windows. Windows hosts native device, extension and recovery features. Use File Explorer for any unsupported shell extensions or locations. File operations use your current permissions.

In AeroDock Settings, **Open This PC and Recycle Bin in AeroFiles** changes the default Open actions of these Windows shell items for your account. This includes the native desktop icons. The icons remain in place. Clear the setting to restore their previous actions. You can also run `& "$env:LOCALAPPDATA\AeroDock\AeroDock.exe" --restore-desktop` in PowerShell.

### Show in folder

When **Open Windows folders and drives in AeroFiles by default** is enabled, AeroFiles registers its active local folder with the Windows shell. Apps that use Windows’ standard Show in folder request can select one or more items, including files and subfolders. AeroFiles reuses matching tabs across both panes. Click **Show in AeroFiles** on a supported dock item or use **Ctrl+Enter** on a local search result to reveal it.

Apps that start Explorer directly can bypass the default handler. For those apps, enable **Show selected files from new Explorer windows in AeroFiles** in Dock settings. This optional fallback checks newly shown Explorer windows for a stable selection, opens it in AeroFiles and asks that window to close after verifying the same selection. Explorer may appear briefly. Windows does not identify the originating command, so another newly opened window with a preselection can also match. Existing windows, input during handoff, virtual locations, slow loads and unsupported paths can stay in Explorer. Use **… → Open in Windows Explorer** to explicitly open Windows Explorer.

For configurable tools, use `AeroDock.exe --select "C:\Photos\Example.jpg"` or `--reveal` with one or more absolute paths in the same directory. The Explorer-style `/select,"C:\Photos\Example.jpg"` is also accepted. These commands select items without opening them.

To include folder windows launched explicitly by other programs, turn on **Also redirect new Explorer windows showing local folders** with folder defaults and the selected-file fallback enabled. AeroFiles waits for an untouched local folder to stabilize and load, then checks the Explorer window again before asking it to close. The explicit Windows Explorer command in AeroFiles bypasses this handoff. Existing windows, multiple tabs, remote locations and slow or changing windows may remain in Explorer.

## Compatibility and troubleshooting

AeroDock uses its own twilight design. It uses the Windows Apps folder for applications and its own index for local name matches. It does not provide web search, jump lists or taskbar previews.

The primary taskbar is hidden until you request the [system tray](#system-tray) or exit AeroDock. Secondary taskbars are unchanged. The dock hides when the foreground window is maximized on the primary display or covers it in fullscreen, including borderless games. It returns when you switch to a smaller window or the desktop. Tap the Windows key to open AeroDock while hidden.

In installed mode, AeroDock temporarily releases the primary taskbar’s reserved bottom strip when Windows exposes a matching work area. The exit handler and recovery process restore it. If an already maximized app keeps the old gap, restore and maximize that window once.

Acrylic and rounding can vary by system build and transparency settings. Window effects use Windows composition APIs including the undocumented SetWindowCompositionAttribute.

Tested on one Windows 11 x64 desktop. Try preview on each new machine, especially with multiple displays or different scaling. If migrating from Windhawk, disable the two styling mods separately when you are ready. The installer leaves them untouched.

## Build only

Run `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1` to compile into the local bin folder using the Windows .NET Framework C# compiler. No NuGet packages are needed.

## Publishing updates

The one-line installer uses the release pinned in get.ps1. After committing changes to the build inputs, update the commit ID and matching file hashes in get.ps1 to publish a new installer version.
