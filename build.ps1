param([string]$Destination = "$PSScriptRoot\bin")
$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/out:$Destination\AeroDock.exe" "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Drawing.dll,Microsoft.CSharp.dll "$PSScriptRoot\Native.cs" "$PSScriptRoot\AeroDock.cs"
if ($LASTEXITCODE) {throw 'AeroDock compilation failed.'}
Copy-Item -LiteralPath "$PSScriptRoot\pins.txt" -Destination $Destination -Force
