# AeroDock 1.12.0. Download only the thirteen inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/27010860801cd3def9706e20eeffd31a30fa16b7'
    $expected = @{
        'AeroDock.cs' = 'E79088DF14D5FC81D733B3B68B5DD6D69CA12FBAFF83F944B6A2A8998A43BE4F'
        'AeroFiles.cs' = '8E6D4AF7A7EB9E12A5A626C62D146B9563006ECC5EB3226BB341CDD14EC56162'
        'build.ps1' = 'D8E5AC82856363CDD795160A81567E756268942CC1BE8A81348CF913E796F94E'
        'DockActions.cs' = '275513B2B6ED0D925119F11C4E9F1425C3DF3F9804983BCE55F586820D69F4BE'
        'DriveSearch.cs' = 'DA5CCD18AF2423A178479B46AFCB337B27FDBF549E96075508CC4CF28D660A13'
        'FileSearch.cs' = 'A4C049CC0CC0288BAD1EDCF4A6CE4D97938104F03FB2DACEB616A100708D5362'
        'FileTools.cs' = 'CA0BA664599DD6577AA0681D534D6500913E930BEFE6CFC3ED2E02F3F9E91E9A'
        'FileViews.cs' = '0FFCD129C104A4BBBD88E9BCDB1623184FD3224AB6B965B4FA6FD7BB3BA42B53'
        'FolderTools.cs' = 'B774510654C2A3FDF8ADCB0F76EC6DEA3E2C50AA859689D27983A1B31F21A276'
        'install.ps1' = '0FE67E86617A6B667DA568A010209B46386D830DF6E7246E8A0FB96BA6A4D236'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = 'D2FF6982E4B7CD6A3785093BDE6EAC6A6A43E2B3E83D9CC1880D5E8DC5A02220'
        'Settings.cs' = '4243C0FAE43D480DC170837ADAA7212820FA260011EBFCA3FC3640E6FAF7BDBA'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.12.0...'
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
