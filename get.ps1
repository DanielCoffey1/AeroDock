# AeroDock 1.10.0. Download only the eleven inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/5cf849c479da289e678402666133535d98a04ad5'
    $expected = @{
        'AeroDock.cs' = '957D86BE7901C8E8A76881C8667F326398E2A23BA2805DD5F0FBF567CE6F558F'
        'AeroFiles.cs' = '99AEB583FE62ECC3DA7F68A00FF1A7B44DD7DD4570F8277676D2EE1AD8B4ECB9'
        'build.ps1' = '1F8DA69C3BD6375163723E3E80EE8F7D9C9347F088BE5756E74900C8B1EC2060'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = 'DA5CCD18AF2423A178479B46AFCB337B27FDBF549E96075508CC4CF28D660A13'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = '4001DE2EA5CC1CCCEA37A62A8F119A335665CD9980F1FD40B1D5CBEF399F2CEC'
        'install.ps1' = 'C7F65A4E502F7CE943401922B818A9FDA5874BAC288D5190646C991D7C8AAC14'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Settings.cs' = '4243C0FAE43D480DC170837ADAA7212820FA260011EBFCA3FC3640E6FAF7BDBA'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.10.0...'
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
