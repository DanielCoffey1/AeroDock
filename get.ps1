# AeroDock 1.5.0. Download only the seven inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/f9726e94a6278ab425fd523f3269099f7ae2c922'
    $expected = @{
        'AeroDock.cs' = 'A15502AB25D26B8D268101D2DE290CD0062E59E3BC2EB441E4C26E6AFDF2B4A5'
        'build.ps1' = 'D8EDCD9E529B2848D4B058A8AA036E5053852E31908CB69736FB7B79A790243A'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'install.ps1' = '34E642F83C0674A0B7893A3EA70B1C17423EA4CA364AE24C9129C6BB979EBDD4'
        'Launcher.cs' = 'FABF994D908FFB8364C37E1F1B710392E4724A8ED5B13FA5C5F03210BE92066F'
        'Native.cs' = '17E0290A010F5C57ECCE370141C0679696AF1EA26FB6EE5609229F7A980A9A2A'
        'Settings.cs' = '0048C19A747AF1A6B91C29A183C3BD3D9FDAD5EADE3E2E40221BFD1D8987C47E'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.5.0...'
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
