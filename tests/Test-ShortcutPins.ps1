param([string]$InternetShortcut)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$dir = Join-Path $temp ("AeroDockPins-" + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $dir
try {
    $test = Join-Path $dir 'PinTest.exe'
    & "$fx\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /main:ShortcutPinTests "/out:$test" "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Data.dll,System.Xml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.CSharp.dll,UIAutomationClient.dll,UIAutomationTypes.dll "$root\*.cs" "$PSScriptRoot\ShortcutPinTests.cs"
    if ($LASTEXITCODE) {throw 'Compilation failed'}
    $url = Join-Path $dir 'Sample.url'
    if ($InternetShortcut) {
        Copy-Item -LiteralPath $InternetShortcut -Destination $url
    } else {
        Add-Type -AssemblyName System.Drawing
        $icon = Join-Path $dir 'sample.ico'
        $out = [IO.File]::Create($icon)
        try {[Drawing.SystemIcons]::Information.Save($out)} finally {$out.Dispose()}
        Set-Content -LiteralPath $url -Encoding Unicode -Value @('[InternetShortcut]','URL=https://example.invalid/',"IconFile=$icon",'IconIndex=0')
    }
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut("$dir\Sample.lnk")
    $link.TargetPath = "$env:WINDIR\System32\notepad.exe"
    $link.Arguments = 'Example.txt'
    $link.Save()
    Set-Content -LiteralPath "$dir\Example.txt" -Value 'Ordinary files stay in place.'
    foreach ($phase in 'drop','restart','repair','missing') {
        if ($phase -eq 'missing') {
            Remove-Item -LiteralPath $url,"$dir\Sample.lnk" -Force
            if (!$InternetShortcut) {Remove-Item -LiteralPath $icon}
        }
        & $test $phase
        if ($LASTEXITCODE) {throw "Pin test failed during $phase"}
    }
} finally {
    $actual = (Resolve-Path -LiteralPath $dir).Path
    if ($actual -eq $dir -and (Split-Path -Parent $actual) -eq $temp.TrimEnd('\') -and (Split-Path -Leaf $actual) -match '^AeroDockPins-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
