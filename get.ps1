# AeroDock 1.7.0. Download only the nine inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/226a3eea316f13aa7d82fc8e6d380c26b5b30416'
    $expected = @{
        'AeroDock.cs' = '0D7D5A34BF87A0F04A6621B534E31ADB66C26C5B1F9F62C22304882431290EDC'
        'build.ps1' = '5FD9534135F264D47255AF09D05F06C727AD2027672AC3463E0B0CCF0CEF11E8'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'DriveSearch.cs' = '728C2EBA6876A7D939B9AC654EC3DAC185A3787BA6334B052A185C593D345C00'
        'FileSearch.cs' = '5BFBCCB0373FADF1EAEE17678BD3552C64EDB29D6E23220C785C5EDBD4AE5723'
        'install.ps1' = '42ED51A63E1401B9C13392AFB06F4097671241F37068A7C63799F8F5E5CC5D12'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = '17E0290A010F5C57ECCE370141C0679696AF1EA26FB6EE5609229F7A980A9A2A'
        'Settings.cs' = '0048C19A747AF1A6B91C29A183C3BD3D9FDAD5EADE3E2E40221BFD1D8987C47E'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.7.0...'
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
