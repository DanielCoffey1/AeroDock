# AeroDock 1.9.0. Download only the ten inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/fa8b37c15f9baac55e02738a4aec3c8f0b77ffca'
    $expected = @{
        'AeroDock.cs' = '2EC7873E74B5D9FC1DE30FDDDCEF8D5311F1605DC95838384CBBFF10EC7E2853'
        'AeroFiles.cs' = 'FE9B5EC6E9CABEF4A4E642BEC8E9DF31B950BF49BB63A0FAA12978590AA9DBD9'
        'build.ps1' = '9585A991EE734C1B72F1A2FEC80182F7CE68E9F560D82D8699814A438AEEB98D'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = 'DA5CCD18AF2423A178479B46AFCB337B27FDBF549E96075508CC4CF28D660A13'
        'FileSearch.cs' = 'B7070203E8DED61BA54227A9F7A21862D157985FF7A83717AAFCEC23ED4A5AEB'
        'install.ps1' = '09F27C4B1A8B481E2B01827464F8C445FD541EEE4943CBF53FE78A285BC4B950'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = '9BDFD77828C32222EF371B6C178511304AF3EC4AF49AA5643A7E8A3F3E858D88'
        'Settings.cs' = '4B6D4DB928CFA578877558BA88BED37B4D077B7512751916A2AF226E2E1B8E45'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.9.0...'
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
