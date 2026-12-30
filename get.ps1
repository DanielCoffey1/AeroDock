# AeroDock 1.19.0. Download only the twenty-seven inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/b4ff1e3d1b951b7d0880284f728eee4e25bafa5f'
    $expected = @{
        'AeroDock.cs' = '717DFCCC9EAE4E899A14ABDE5375A4D362128756B27AC69395943B3C8EEAF37B'
        'AeroFiles.cs' = 'C7F8D459EC0429360F18A8F87FE2E97EB66E483F55565347083CE0097B0FC1BC'
        'ArchiveBrowser.cs' = '5F7A53D233F199F63B7DA8D1A7FD57A6FAD2C1FFADB8EA4F9269F1AFBAC43009'
        'Atelier.cs' = '19F097FBF7D772FE9BED3E604D917D900AD5BF540AFFB9D83D56FFDF925F1C6C'
        'build.ps1' = 'D68D51A3A19CB29323231FA3633FCDFB0FEA4A38341298B48B70A4C87E8D0FC6'
        'DockActions.cs' = '0C0186F4B46F7BF16D25CF29E34CE8B1CC43F6B2B36F300EA3563CF9B197FF2E'
        'DriveSearch.cs' = 'D9E1FD131EBE030D3F9311B602E476DCFFEED085AFA5DA92623579AD20D7996B'
        'FileSearch.cs' = '783449BDE0F22B05F3980B923BA3AF8DF03B29C6CB382AA1AFEFA3CF8C43042C'
        'FileTools.cs' = 'DAB4D241085EF73373DAFBC973351FA1241768756F3A29300286D1C6EF631285'
        'FileViews.cs' = '8D1F965CAEE1FE3A113ED8DADBF6895F506E699BDA4829EC84F94811F2B3765D'
        'FolderRouting.cs' = 'A9A685EA14D4756B6AB253914D18F42CBE6DE3219E9C303689DDC4986FE23AEF'
        'FolderTools.cs' = '4FB3BE0B204C5C5C983A9EAF291303FF47FF1C3F295F2C83A0266C841A03E95B'
        'install.ps1' = 'C5FE10E61E67DC3500B25566561E2A9C59379438975D40EFFC63724F582AFD73'
        'Launcher.cs' = 'C047474869B7E32A3E81636E9253E3DEF1E3883D5DB987B6FB006926ABC22477'
        'LauncherView.cs' = 'BE101A1B697E5F602E619A2A24C691E054B166F87B17924A706EA45948A43C96'
        'MoreActions.cs' = '27A66C7837BA0A045E34F9573D80417EC7ABE7AD02672FB8F2FE7872B844E881'
        'Native.cs' = '6F4D5C3E5B47AAB47587893861D452B4280341BC4C0399EB55AC2C1E7E168057'
        'Navigation.cs' = 'AC26E0CC54FAB3277766DD065BBAA370650879B3707AD4E5576FE399E63C28B8'
        'RecycleTab.cs' = '64FE3A22F3D6E3781AB73661698A83C80FFB759CC5AD10C81F29E6755E7FB61A'
        'RevealBridge.cs' = 'F6354E4E731B602C3F3CCCD323A536175B7359D760B421C56CD572C40F675A0D'
        'SearchTools.cs' = 'A174CBED4B26C0CC4D0E2B5061E06B7336CA4D30DA0117901C9E56DD3B00FF8E'
        'Settings.cs' = '34101A3217DDB539BA3A988DAFEA7832945FD4BD4D0DED0879C290E769DCF275'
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
        Write-Host 'Downloading AeroDock 1.19.0...'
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
