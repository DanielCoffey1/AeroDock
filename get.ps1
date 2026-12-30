# AeroDock 1.18.0. Download only the twenty-five inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/7707b5729c640636dd583016099f321739e8e748'
    $expected = @{
        'AeroDock.cs' = 'BA1AE8FEC1D959DFF7A515D65D547509C14038C63A009AFCE04E309EDD76696D'
        'AeroFiles.cs' = 'EBDB81180A8BDA1B04A10AA58C3BDC6EEE5B778A3C6B4714BCC7BD92444193E3'
        'ArchiveBrowser.cs' = 'D6D944065CB17B3F0AA23F396CE91732AB26DE390D3ECC70FD6DDCA07642411A'
        'build.ps1' = '4C4F77EEBFD31944D4B7D1E5A900B32063497DCDC1DC95A21C57905EA21E065E'
        'DockActions.cs' = '6F005A74AD2A3A34652DB84BEF5254D8D2242D6B7EF522885517AA20614EC514'
        'DriveSearch.cs' = '1577CB59A20171440CA902FDC1924C43D2B0BBD110116FEDAE258AC9B659808C'
        'FileSearch.cs' = '5EBE1F01C5B7F044C196C63FA1A11B8A18D4F321BF9CC74A2E43DC881830D97D'
        'FileTools.cs' = '128DF31ECDF2C08753C2C6CE8A24EE672560D1F716B53CF8C42CE197D4A587C0'
        'FileViews.cs' = '43F5E0C2133ED39DD5EDDA0FD9AC893D0497B0852B6E7002B50D7133CFC231DD'
        'FolderRouting.cs' = 'E3E66A3998549A5A95744F5461A26B874631C6EC7F504EC1C3C5C9C4A65E7433'
        'FolderTools.cs' = '02C768D21660BEDDEBE831190A453735F60A779EDE1D57227C5B758FDE1D737D'
        'install.ps1' = '6814FDB3493495DA4DFB9C9282458A5061AB7B60714DE932A2405716E4D5FBB5'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'MoreActions.cs' = '2FDEC2823F7A71E7D6DBDF05236D26E509DD80A061BC149CC4517FBDDBB493B6'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Navigation.cs' = '047FA0A00B0E58A863CFF95B5F17D6B09D73D4B991C014910059B18A63FB9E5F'
        'RecycleTab.cs' = 'ED97F8FB7D1CF1E873F83D41BE6A28652E2D6F50449B9BE23710FB58067E1684'
        'RevealBridge.cs' = 'C6B2FB49590FA5E9585D2DC64F0CC7A0A79B5536DDF245EC744AC5F3A4B36024'
        'SearchTools.cs' = 'B3EA2201B81ADC1D5AD706F42F5A7F5E0460F8B6EC83FF8EDA99A43E2006A110'
        'Settings.cs' = 'D460C478BED92F94EA7888681C16CE539D9BF999A183FB8CF97E1732D757E902'
        'ShellSelection.cs' = 'A5CA9469475F5ED6B94234EBF8AA731277BEC5570E0F27638EB63209D6C708E5'
        'ShellTools.cs' = '98179B0C12F08A0764B60AF7FFC02ABB909327BE69A56A8224D82DE058323B55'
        'ShellWindow.cs' = '4001863736999207C6C29EC19F2A7E0FB36F1A4B37BA5F294083D8BB20210E70'
        'TransferQueue.cs' = '83EC9863DB240C3BB426E5F47D06387D4754CF83234F4D80EF36F679C80717BF'
        'WorkspaceTools.cs' = '13A62A1552A72BD75BA9A47B0D37F02085FCC515CD02A06995C2FE430C56197D'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.18.0...'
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
