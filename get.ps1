# AeroDock 1.17.0. Download only the twenty-three inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/b4c09063d00f19e43f7970ce790820c122327991'
    $expected = @{
        'AeroDock.cs' = '5FB42A10696C7B0387C41EE16BCA14DE7F63708725103A938B3CD191F40FE58E'
        'AeroFiles.cs' = '87E220A978FE7D00EF810357EE4003F4DAF9CA8FF9128D99B3B83C3F4003BC16'
        'ArchiveBrowser.cs' = 'D6D944065CB17B3F0AA23F396CE91732AB26DE390D3ECC70FD6DDCA07642411A'
        'build.ps1' = 'CF4D7C0855342370A3B8307366F6C1BE77B63717CCCF0340EBC3684DCE0CD473'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = '1577CB59A20171440CA902FDC1924C43D2B0BBD110116FEDAE258AC9B659808C'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = '526A0AC7D54B844E088CC1213E98458B6C591961F83A1E69F5FFAE0B3333A6F2'
        'FileViews.cs' = '43F5E0C2133ED39DD5EDDA0FD9AC893D0497B0852B6E7002B50D7133CFC231DD'
        'FolderRouting.cs' = 'F3135991FB660AF5F3398BCA7142CC9C4B2018DD635A0818F03916F9850D20CC'
        'FolderTools.cs' = '02C768D21660BEDDEBE831190A453735F60A779EDE1D57227C5B758FDE1D737D'
        'install.ps1' = '58B2CF5943D1FA5E47C0C675E7DAD3066C9750915F28BFB6B1E0CD1CAF1D7342'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'MoreActions.cs' = '2FDEC2823F7A71E7D6DBDF05236D26E509DD80A061BC149CC4517FBDDBB493B6'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Navigation.cs' = '047FA0A00B0E58A863CFF95B5F17D6B09D73D4B991C014910059B18A63FB9E5F'
        'RecycleTab.cs' = 'ED97F8FB7D1CF1E873F83D41BE6A28652E2D6F50449B9BE23710FB58067E1684'
        'SearchTools.cs' = 'B3EA2201B81ADC1D5AD706F42F5A7F5E0460F8B6EC83FF8EDA99A43E2006A110'
        'Settings.cs' = '4944A72B6E18E64FFC378067945FB865D090E5C9B8737A8CD2C4534FB7216EF8'
        'ShellTools.cs' = '98179B0C12F08A0764B60AF7FFC02ABB909327BE69A56A8224D82DE058323B55'
        'ShellWindow.cs' = '4001863736999207C6C29EC19F2A7E0FB36F1A4B37BA5F294083D8BB20210E70'
        'TransferQueue.cs' = '83EC9863DB240C3BB426E5F47D06387D4754CF83234F4D80EF36F679C80717BF'
        'WorkspaceTools.cs' = '13A62A1552A72BD75BA9A47B0D37F02085FCC515CD02A06995C2FE430C56197D'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.17.0...'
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
