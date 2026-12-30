# AeroDock 1.8.0. Download only the nine inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/eee98ce7a7e5bf93334431dc1440daf845f8489d'
    $expected = @{
        'AeroDock.cs' = '865C4A3B3C06E66D4FBAD6CBEF783804A200D1559AFFBAC988D5DC4054FDD758'
        'build.ps1' = '5D91349E761B7E4AB73F456CD9AD2A09935B66887A6B52781ABBF57932442BD4'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'DriveSearch.cs' = 'DA5CCD18AF2423A178479B46AFCB337B27FDBF549E96075508CC4CF28D660A13'
        'FileSearch.cs' = '55532D90AEACFC8C930CECAA6257DD5BE408BC2185205E3AA04394D68C667461'
        'install.ps1' = '54F877EBBBEBA0D55A569C140CED6EE73D7C55A8F59D3AB3F49799A667AE1D45'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = '17E0290A010F5C57ECCE370141C0679696AF1EA26FB6EE5609229F7A980A9A2A'
        'Settings.cs' = '5096F38CC9A51723CE6AB9373591567BDCCE213BA1604578288942D3BB05EB0D'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.8.0...'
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
