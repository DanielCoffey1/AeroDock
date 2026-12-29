# AeroDock 1.3.0. Download only the six inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/d21e680b96011f94e35fb36fdec41e2a1250eb7d'
    $expected = @{
        'AeroDock.cs' = '5542B0B1F2F0E10179E9473692F78EBF2E2F1FC1E8B7A3946F35E95206824E1D'
        'build.ps1' = '84A28FBC68036A67C6AA82CC58286D61F4F1E9AB5E0AFC7A21390AFB7CC10ABD'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'install.ps1' = 'E7EA509859D647870A7EA931ADC1F3ABFC60578F26B953EDA23E8EA33A47156B'
        'Native.cs' = 'BDAD82F01444645055B18B05C85EB7E6D280A50F8D9B09C1D9EC7BDD024154F8'
        'Settings.cs' = '0048C19A747AF1A6B91C29A183C3BD3D9FDAD5EADE3E2E40221BFD1D8987C47E'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.3.0...'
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
