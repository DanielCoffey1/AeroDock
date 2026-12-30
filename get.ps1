# AeroDock 1.11.0. Download only the twelve inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/0baa3d9eab0a36852a68f21a0a062793da15ecec'
    $expected = @{
        'AeroDock.cs' = '70FCEDE6ED282374DE14133D8B2E40BD8D83AB6A6946093D6691F5194D42E24E'
        'AeroFiles.cs' = '4156F346BEE14F45D090CAE94587F06E0423E26C272DBD60E4FD4D1960A88A1D'
        'build.ps1' = '85397D4BF971161F0F76889CBFDBAA1A91840A61FAC8C90E6D8453F462466408'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = 'DA5CCD18AF2423A178479B46AFCB337B27FDBF549E96075508CC4CF28D660A13'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = 'CA0BA664599DD6577AA0681D534D6500913E930BEFE6CFC3ED2E02F3F9E91E9A'
        'FileViews.cs' = '22A452B2072A588E15FC81CDD122123EB6AA8AB2ACEB5C1D7CB0C8E2020920F2'
        'install.ps1' = '0DC2C4591244E42EED0038572C4F71A02CCDF6C0C06ACE2D53850866B3845859'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Settings.cs' = '4243C0FAE43D480DC170837ADAA7212820FA260011EBFCA3FC3640E6FAF7BDBA'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.11.0...'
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
