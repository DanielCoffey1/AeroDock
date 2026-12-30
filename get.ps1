# AeroDock 1.15.0. Download only the twenty-one inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/3d025a2907d865447737cd73c06bc1844c83b789'
    $expected = @{
        'AeroDock.cs' = 'FE6AA2B2ECF732B2B2EEA52C64A55543CD3AC6849209E605384AD3B26AC0FAE9'
        'AeroFiles.cs' = 'D71279D9E423BA8E0CF6CB409AF7633C8F93765D1F1CF7D169A10C8DCF26CC9A'
        'ArchiveBrowser.cs' = 'D6D944065CB17B3F0AA23F396CE91732AB26DE390D3ECC70FD6DDCA07642411A'
        'build.ps1' = '8BA3867D51984CFC3C9DD83E09D327B1C1945DA9481625001C6A7C3E80221CFD'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = '1577CB59A20171440CA902FDC1924C43D2B0BBD110116FEDAE258AC9B659808C'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = '526A0AC7D54B844E088CC1213E98458B6C591961F83A1E69F5FFAE0B3333A6F2'
        'FileViews.cs' = '43F5E0C2133ED39DD5EDDA0FD9AC893D0497B0852B6E7002B50D7133CFC231DD'
        'FolderTools.cs' = '02C768D21660BEDDEBE831190A453735F60A779EDE1D57227C5B758FDE1D737D'
        'install.ps1' = '81FAD446E01C97CCDD799DB2EBE74271E5EB9ADC435756109D7B12503E7B647A'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'MoreActions.cs' = '2FDEC2823F7A71E7D6DBDF05236D26E509DD80A061BC149CC4517FBDDBB493B6'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Navigation.cs' = '047FA0A00B0E58A863CFF95B5F17D6B09D73D4B991C014910059B18A63FB9E5F'
        'SearchTools.cs' = 'B3EA2201B81ADC1D5AD706F42F5A7F5E0460F8B6EC83FF8EDA99A43E2006A110'
        'Settings.cs' = '4243C0FAE43D480DC170837ADAA7212820FA260011EBFCA3FC3640E6FAF7BDBA'
        'ShellTools.cs' = '98179B0C12F08A0764B60AF7FFC02ABB909327BE69A56A8224D82DE058323B55'
        'ShellWindow.cs' = '4001863736999207C6C29EC19F2A7E0FB36F1A4B37BA5F294083D8BB20210E70'
        'TransferQueue.cs' = '83EC9863DB240C3BB426E5F47D06387D4754CF83234F4D80EF36F679C80717BF'
        'WorkspaceTools.cs' = 'C098E495E769D2D813B6770E4DEB2FDCC05AC511ADBF39C045E20A8742B2AF7B'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.15.0...'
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
