param([string]$AppName)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$test = Join-Path ([IO.Path]::GetTempPath()) ("AeroDockTest-" + [Guid]::NewGuid().ToString("N") + ".exe")
try {
    & "$fx\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /main:CatalogTests "/out:$test" "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Data.dll,System.Xml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.CSharp.dll,UIAutomationClient.dll,UIAutomationTypes.dll "$root\*.cs" "$PSScriptRoot\AppCatalogTests.cs"
    if ($LASTEXITCODE) {throw 'Compilation failed'}
    if ($AppName) {& $test $AppName} else {& $test}
    if ($LASTEXITCODE) {throw 'App catalog test failed'}
} finally {
    if (Test-Path -LiteralPath $test) {Remove-Item -LiteralPath $test}
}
