# AeroDock 1.4.0. Download only the six inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/f9e1aa039644e65940220725dc2b0ad8f7a2a71d'
    $expected = @{
        'AeroDock.cs' = '2D20DC7FD5CF09A5A1733CA82D47AB0498D36BD179CEA7F12BB707CBFCB0BEAA'
        'build.ps1' = '84A28FBC68036A67C6AA82CC58286D61F4F1E9AB5E0AFC7A21390AFB7CC10ABD'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'install.ps1' = '3FF35013345BFC7245B0FB5B50E63D146A2019552A2A83DE929884611A62BBF2'
        'Native.cs' = '17E0290A010F5C57ECCE370141C0679696AF1EA26FB6EE5609229F7A980A9A2A'
        'Settings.cs' = '0048C19A747AF1A6B91C29A183C3BD3D9FDAD5EADE3E2E40221BFD1D8987C47E'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.4.0...'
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
