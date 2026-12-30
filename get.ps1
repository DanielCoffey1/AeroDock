# AeroDock 1.6.0. Download only the eight inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/a9acf1404639e82922163980d66f5462edd32c42'
    $expected = @{
        'AeroDock.cs' = 'C7C00A2F296B0C4ACA395AF873B17223913167ED8CA68260C14ACCF1B669FD30'
        'build.ps1' = 'D326086AD89F03A594F38DF531FF93C6081919D6A756AA6A361FA50F70A256A0'
        'DockActions.cs' = '18C1BBDE0C7713221D1D90ACC10171509556AACF6715ABB99030EFF4BE0FFB16'
        'FileSearch.cs' = 'E3059E5FBA7A9FE3F7C0C2B4A5F4ABE462A4E0D86D5F0F79D264679F1F9511B4'
        'install.ps1' = '3E0116FAF60F7E5DFD8D9A393D2E1AA1C5C88BCC152D842FFA99D68ADAB18D15'
        'Launcher.cs' = '9EABFA4EC8BCD9B305937257761E0541BB1F463391FD5530FE971C11D1D2BD38'
        'Native.cs' = '17E0290A010F5C57ECCE370141C0679696AF1EA26FB6EE5609229F7A980A9A2A'
        'Settings.cs' = '0048C19A747AF1A6B91C29A183C3BD3D9FDAD5EADE3E2E40221BFD1D8987C47E'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.6.0...'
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
