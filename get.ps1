# AeroDock 1.14.0. Download only the seventeen inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/747a72f47712f1872dcc631c66d1a68220e72b62'
    $expected = @{
        'AeroDock.cs' = '1A2F07FD24E3C854BE76B273F7B5B230425E4B5E1DDD969A357C296B1A7C76D9'
        'AeroFiles.cs' = '8F0EA8C28BDA4CBEC8D86CF918127BDA9146528FE093A4C73390759D998BA303'
        'build.ps1' = 'A53A98F6E9617BCBC8F162226DCD4B4CB0A2B9613984A7230D19A2299917BBF0'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = '79C130A05061E731409492CCDBE7C81B3C106738F2B456FB46C39EB3A95B39DE'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = '526A0AC7D54B844E088CC1213E98458B6C591961F83A1E69F5FFAE0B3333A6F2'
        'FileViews.cs' = '43F5E0C2133ED39DD5EDDA0FD9AC893D0497B0852B6E7002B50D7133CFC231DD'
        'FolderTools.cs' = '02C768D21660BEDDEBE831190A453735F60A779EDE1D57227C5B758FDE1D737D'
        'install.ps1' = 'EBDD95ACAB9E78A32060F6967A4699D5E5BA8948D91ECAEC1B7F465AD06EA50D'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'MoreActions.cs' = '9BC1F0BFE1A52A79B817D770D7E61211525D26D12EB57405628F5E278260E882'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Navigation.cs' = '047FA0A00B0E58A863CFF95B5F17D6B09D73D4B991C014910059B18A63FB9E5F'
        'SearchTools.cs' = '8674B664F5537D44EDF25AC4E686697115D543B8BE9E24B8CF3D07296E533B5E'
        'Settings.cs' = '4243C0FAE43D480DC170837ADAA7212820FA260011EBFCA3FC3640E6FAF7BDBA'
        'WorkspaceTools.cs' = '310B61841D8F7E33D1DD7DD9FCA9B97C81911F09A8689DA9A770CB03E38592A7'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.14.0...'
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
