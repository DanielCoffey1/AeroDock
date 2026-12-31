param([string]$Destination = "$PSScriptRoot\bin")
$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(128,128)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$png = [IO.MemoryStream]::new()
try {
    $graphics.SmoothingMode = 'AntiAlias'
    $colors = '#EBE2FF','#D8B9FF','#C1B0FF','#9984ED'
    for ($i=0;$i -lt 4;$i++) {
        $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($colors[$i]))
        try {$graphics.FillRectangle($brush, [int](8+($i%2)*60), [int](8+[Math]::Floor($i/2)*60), 52, 52)} finally {$brush.Dispose()}
    }
    $bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
    $writer = [IO.BinaryWriter]::new([IO.File]::Create("$Destination\AeroDock.ico"))
    try {
        $writer.Write([byte[]](0,0,1,0,1,0,128,128,0,0,1,0,32,0))
        $writer.Write([int]$png.Length)
        $writer.Write([int]22)
        $writer.Write($png.ToArray())
    } finally {$writer.Dispose()}
} finally {$graphics.Dispose(); $bitmap.Dispose(); $png.Dispose()}
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/win32icon:$Destination\AeroDock.ico" "/out:$Destination\AeroDock.exe" "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Data.dll,System.Xml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.CSharp.dll,UIAutomationClient.dll,UIAutomationTypes.dll "$PSScriptRoot\Native.cs" "$PSScriptRoot\AeroDock.cs" "$PSScriptRoot\DesktopTheme.cs" "$PSScriptRoot\TwilightArt.cs" "$PSScriptRoot\SystemTray.cs" "$PSScriptRoot\AppCatalog.cs" "$PSScriptRoot\Settings.cs" "$PSScriptRoot\DockActions.cs" "$PSScriptRoot\Launcher.cs" "$PSScriptRoot\FileSearch.cs" "$PSScriptRoot\DriveSearch.cs" "$PSScriptRoot\AeroFiles.cs" "$PSScriptRoot\FileTools.cs" "$PSScriptRoot\ShortcutPins.cs" "$PSScriptRoot\FileViews.cs" "$PSScriptRoot\FolderTools.cs" "$PSScriptRoot\Navigation.cs" "$PSScriptRoot\MoreActions.cs" "$PSScriptRoot\SearchTools.cs" "$PSScriptRoot\WorkspaceTools.cs" "$PSScriptRoot\ShellWindow.cs" "$PSScriptRoot\ShellTools.cs" "$PSScriptRoot\ArchiveBrowser.cs" "$PSScriptRoot\TransferQueue.cs" "$PSScriptRoot\FolderRouting.cs" "$PSScriptRoot\RecycleTab.cs" "$PSScriptRoot\RevealBridge.cs" "$PSScriptRoot\ShellSelection.cs" "$PSScriptRoot\Atelier.cs" "$PSScriptRoot\LauncherView.cs" "$PSScriptRoot\DialogBridge.cs" "$PSScriptRoot\FilePicker.cs" "$PSScriptRoot\PickerIntegration.cs"
if ($LASTEXITCODE) {throw 'AeroDock compilation failed.'}
