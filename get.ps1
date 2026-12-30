# AeroDock 1.16.0. Download only the twenty-three inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/0499025744f26dbb85285636b5e001dfa7532c39'
    $expected = @{
        'AeroDock.cs' = '03D0DC34574213A5E77FEEAEB3C4A4AAFE225A43FC2434D6D00796EACAF34809'
        'AeroFiles.cs' = 'A20A6FFA73A8DEDFA2F30BE17C76123E762A63D2625AF2A57C1E8684F6B285CC'
        'ArchiveBrowser.cs' = 'D6D944065CB17B3F0AA23F396CE91732AB26DE390D3ECC70FD6DDCA07642411A'
        'build.ps1' = 'CF4D7C0855342370A3B8307366F6C1BE77B63717CCCF0340EBC3684DCE0CD473'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = '1577CB59A20171440CA902FDC1924C43D2B0BBD110116FEDAE258AC9B659808C'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = '526A0AC7D54B844E088CC1213E98458B6C591961F83A1E69F5FFAE0B3333A6F2'
        'FileViews.cs' = '43F5E0C2133ED39DD5EDDA0FD9AC893D0497B0852B6E7002B50D7133CFC231DD'
        'FolderRouting.cs' = '98070A594ED6D2E1602A544886047E6F1B1B921CA4420CF99297CD8E0937969D'
        'FolderTools.cs' = '02C768D21660BEDDEBE831190A453735F60A779EDE1D57227C5B758FDE1D737D'
        'install.ps1' = '3554154CFD2AD6BE08C58BFC10CC23CD1CF0249BA33A755179AA4F3ED8364FE5'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'MoreActions.cs' = '2FDEC2823F7A71E7D6DBDF05236D26E509DD80A061BC149CC4517FBDDBB493B6'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Navigation.cs' = '047FA0A00B0E58A863CFF95B5F17D6B09D73D4B991C014910059B18A63FB9E5F'
        'RecycleTab.cs' = '20D49FC921F112F0CC2A04193D2062E08770F9819191FA1A4529C6BBCF057535'
        'SearchTools.cs' = 'B3EA2201B81ADC1D5AD706F42F5A7F5E0460F8B6EC83FF8EDA99A43E2006A110'
        'Settings.cs' = 'FA737B7D5745DF92A888AC9A40A8D8D81E57CD539ED9B0D48F42E5B30C9E61BC'
        'ShellTools.cs' = '98179B0C12F08A0764B60AF7FFC02ABB909327BE69A56A8224D82DE058323B55'
        'ShellWindow.cs' = '4001863736999207C6C29EC19F2A7E0FB36F1A4B37BA5F294083D8BB20210E70'
        'TransferQueue.cs' = '83EC9863DB240C3BB426E5F47D06387D4754CF83234F4D80EF36F679C80717BF'
        'WorkspaceTools.cs' = '0271F033B8604845C889CAB27FB80AD14050A351F1CC28DAC4035C63C0096C27'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.16.0...'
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
