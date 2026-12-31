# AeroDock 1.22.0. Download only the inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/8780aae6e75a98a7ea826489ef0679c120a25ace'
    $expected = @{
        'AeroDock.cs' = 'A710B01588DC2677956B5E4A621FF209222FFFBA554C9EFDDA68BBEBA6AF2103'
        'AeroFiles.cs' = '2B055F06F7C351744A80E3FA818BA0DD69EAB4150BF5F2E7E873BB1E728A3028'
        'AppCatalog.cs' = 'D6A1F2C8020AADEC181C819A052F946A10434AB79E7B8FA520FA88DBCFF9A65C'
        'ArchiveBrowser.cs' = '09652E1F0EC5775A3FCD1260A7B8C9803B32E1FBA77D0465509A658946790CED'
        'Atelier.cs' = '7944A78F1A9692E87349FE11D61A797877C62D4C7AF02D5B2CB92D8E2571B780'
        'build.ps1' = '63EE408ECE1DB7CC88B99FE791E65A2E4E4EEB67AC50F9747AD5937701DFC498'
        'DialogBridge.cs' = '7BD35975686D62FEEF87ABE47DBF88A8F4B42E64ED5FAF6B4651D0996280B5BA'
        'DockActions.cs' = '0C0186F4B46F7BF16D25CF29E34CE8B1CC43F6B2B36F300EA3563CF9B197FF2E'
        'DriveSearch.cs' = 'D9E1FD131EBE030D3F9311B602E476DCFFEED085AFA5DA92623579AD20D7996B'
        'FilePicker.cs' = '79289EC28E1CD08C8F1EE10451B2A11A45106EAB99E9B1C1CF0840AB61756CDE'
        'FileSearch.cs' = '0BE49F81D28AEFE9F4C06E50FDE670DA0E2EC44DAEC586754E59BD982DBC316E'
        'FileTools.cs' = 'B6CD97FE1B4B96570BC755AAFB143A6E198B3DA463EEA8AFABF6B3C82C3C3B31'
        'FileViews.cs' = '8D1F965CAEE1FE3A113ED8DADBF6895F506E699BDA4829EC84F94811F2B3765D'
        'FolderRouting.cs' = 'A9A685EA14D4756B6AB253914D18F42CBE6DE3219E9C303689DDC4986FE23AEF'
        'FolderTools.cs' = '4349D5843C7E572E5E8E4600565019EF2BBF1FC310B94CCA5A9603CDDBAF4949'
        'install.ps1' = 'D473EF17B874225B2B7F6F0755BE67B37AA0E0BDB69ECE32CE8FB87B92E1FDBA'
        'Launcher.cs' = 'C047474869B7E32A3E81636E9253E3DEF1E3883D5DB987B6FB006926ABC22477'
        'LauncherView.cs' = 'BE101A1B697E5F602E619A2A24C691E054B166F87B17924A706EA45948A43C96'
        'MoreActions.cs' = '9FED3668A37B0C43D7D624B68A2D1AA73C0C6749151416660EC8036857647FB3'
        'Native.cs' = '6F4D5C3E5B47AAB47587893861D452B4280341BC4C0399EB55AC2C1E7E168057'
        'Navigation.cs' = 'AC26E0CC54FAB3277766DD065BBAA370650879B3707AD4E5576FE399E63C28B8'
        'PickerIntegration.cs' = '15EFF44AC7FA2F3911FC2FB13481D42B34E857CAF825D01F576A714C4560DC0F'
        'RecycleTab.cs' = '64FE3A22F3D6E3781AB73661698A83C80FFB759CC5AD10C81F29E6755E7FB61A'
        'RevealBridge.cs' = '3484BB03C9E9D09342320105B6BD3DD366DE692D917235AC0EFBC7766CF7498F'
        'SearchTools.cs' = 'A174CBED4B26C0CC4D0E2B5061E06B7336CA4D30DA0117901C9E56DD3B00FF8E'
        'Settings.cs' = 'CB14369FE7FF6A34A7E9943DE06D88F54184B4F45EC289028594182A6932CBCF'
        'ShellSelection.cs' = 'AD4FAFBF86E7120EE00C9A9F0351A02136CDE06485A49B4AE7E0180607563EC5'
        'ShellTools.cs' = 'AFF4509DFA1913BBAF82ECAB9EAA1470BA0474DB1E6DE01D9AF3A0D44A81E857'
        'ShellWindow.cs' = '8DFA5606BF6C7D99E87753725D2DE516700441DDCCF3C9D74E62E74A3BDCDF19'
        'TransferQueue.cs' = 'B914749E0F658CC2BADBF80B66627A8E7CDA8BCEFCC622735CD9C7ECDEEF8B74'
        'WorkspaceTools.cs' = '172861C83B22AC2A232D123D400CD0D094F475439A1B1B1B4C686635A3B33A69'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.22.0...'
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
