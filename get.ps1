# AeroDock 1.2.0. Download only the five inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/b053d20b646f7375367503bf9a2849acdfa07743'
    $expected = @{
        'AeroDock.cs' = 'C4586A3416DD7CBC78E12F76460DC647A09F2CCD932B2CE5588E02C7338427F2'
        'build.ps1' = '5A734815F9EB4B3B4B0C91C3AFFA1032C90472C1375411E3D9124D9A69AE131C'
        'install.ps1' = '17F882BE5AE8F971EE86FFC8914A17249BCBA4264526E871DF440290E85768DF'
        'Native.cs' = 'BDAD82F01444645055B18B05C85EB7E6D280A50F8D9B09C1D9EC7BDD024154F8'
        'Settings.cs' = '4AAAA34B71F9ABE13C474EF63A0E5ACA19861AA25D6FEBC502707F19B7E0917D'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.2.0...'
        foreach ($name in $expected.Keys) {
            $path = Join-Path $dir $name
            $client.DownloadFile("$base/$name",$path)
            if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected[$name]) {
                throw "Unexpected content in $name. Installation stopped."
            }
        }
        & "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy RemoteSigned -File "$dir\install.ps1"
        if ($LASTEXITCODE -ne 0) {throw "AeroDock setup failed ($LASTEXITCODE)."}
    } finally {
        $client.Dispose()
        foreach ($name in @($expected.Keys) + @('bin\AeroDock.ico','bin\AeroDock.exe')) {
            $path = Join-Path $dir $name
            if (Test-Path -LiteralPath $path -PathType Leaf) {Remove-Item -LiteralPath $path -Force}
        }
        foreach ($folder in @("$dir\bin",$dir)) {
            if ((Test-Path -LiteralPath $folder) -and !(Get-ChildItem -LiteralPath $folder -Force)) {
                [IO.Directory]::Delete($folder)
            }
        }
    }
}
