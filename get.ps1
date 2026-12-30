# AeroDock 1.20.0. Download only the thirty inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/fd631fa31cb5e42fa98ae671c762c8071c84770e'
    $expected = @{
        'AeroDock.cs' = '9224C99511306155847BCBF57591FE8F9F0E93E3FCF57452C82854335B01A306'
        'AeroFiles.cs' = '2B055F06F7C351744A80E3FA818BA0DD69EAB4150BF5F2E7E873BB1E728A3028'
        'ArchiveBrowser.cs' = '09652E1F0EC5775A3FCD1260A7B8C9803B32E1FBA77D0465509A658946790CED'
        'Atelier.cs' = '19F097FBF7D772FE9BED3E604D917D900AD5BF540AFFB9D83D56FFDF925F1C6C'
        'build.ps1' = '0F4A7B7648430923A7BFC6075DE58386AC6831BCA471C448A7B290B692ECCCAB'
        'DialogBridge.cs' = '7BD35975686D62FEEF87ABE47DBF88A8F4B42E64ED5FAF6B4651D0996280B5BA'
        'DockActions.cs' = '0C0186F4B46F7BF16D25CF29E34CE8B1CC43F6B2B36F300EA3563CF9B197FF2E'
        'DriveSearch.cs' = 'D9E1FD131EBE030D3F9311B602E476DCFFEED085AFA5DA92623579AD20D7996B'
        'FilePicker.cs' = '79289EC28E1CD08C8F1EE10451B2A11A45106EAB99E9B1C1CF0840AB61756CDE'
        'FileSearch.cs' = '99086CFA7F8C978D60A390BE04E74CE6D482D2633FEBCE4A642128334B92AEFC'
        'FileTools.cs' = '53B6F36B97AF5E780EB7177C345721041D418B61D6DCF81B42D4765ECDAC0724'
        'FileViews.cs' = '8D1F965CAEE1FE3A113ED8DADBF6895F506E699BDA4829EC84F94811F2B3765D'
        'FolderRouting.cs' = 'A9A685EA14D4756B6AB253914D18F42CBE6DE3219E9C303689DDC4986FE23AEF'
        'FolderTools.cs' = '4349D5843C7E572E5E8E4600565019EF2BBF1FC310B94CCA5A9603CDDBAF4949'
        'install.ps1' = '7E49C6A7C85589CD74554D1378F6A7699A1BA332AEA6CA46F8A5FCD5A10E1129'
        'Launcher.cs' = 'C047474869B7E32A3E81636E9253E3DEF1E3883D5DB987B6FB006926ABC22477'
        'LauncherView.cs' = 'BE101A1B697E5F602E619A2A24C691E054B166F87B17924A706EA45948A43C96'
        'MoreActions.cs' = '27A66C7837BA0A045E34F9573D80417EC7ABE7AD02672FB8F2FE7872B844E881'
        'Native.cs' = '6F4D5C3E5B47AAB47587893861D452B4280341BC4C0399EB55AC2C1E7E168057'
        'Navigation.cs' = 'AC26E0CC54FAB3277766DD065BBAA370650879B3707AD4E5576FE399E63C28B8'
        'PickerIntegration.cs' = '15EFF44AC7FA2F3911FC2FB13481D42B34E857CAF825D01F576A714C4560DC0F'
        'RecycleTab.cs' = '64FE3A22F3D6E3781AB73661698A83C80FFB759CC5AD10C81F29E6755E7FB61A'
        'RevealBridge.cs' = '3484BB03C9E9D09342320105B6BD3DD366DE692D917235AC0EFBC7766CF7498F'
        'SearchTools.cs' = 'A174CBED4B26C0CC4D0E2B5061E06B7336CA4D30DA0117901C9E56DD3B00FF8E'
        'Settings.cs' = 'A48294042171E57F0D10282882BC0ECEF1BAAE0433E155EEC0FB0C92A775C72B'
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
        Write-Host 'Downloading AeroDock 1.20.0...'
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
