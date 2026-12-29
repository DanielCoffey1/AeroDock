# AeroDock 1.1.0. Download only the five inputs needed to build and install.
& {
    $ErrorActionPreference = 'Stop'
    $base = 'https://raw.githubusercontent.com/DanielCoffey1/AeroDock/259f54017d2200bfbd6ca1ecf102458426a61da6'
    $expected = @{
        'AeroDock.cs' = '87E3216FB551290D86A4DB4210BBD8FAADC50D00E47A4DAAE81944BA7F2C36BB'
        'build.ps1' = '622686724E259FE65A414932E5C69F212B94810F2D5E51F991CCF521CAA6EEA5'
        'install.ps1' = '9013186E14A5492E180539567DBEA37593A987D08B748A4737FB39386BB7D615'
        'Native.cs' = 'BDAD82F01444645055B18B05C85EB7E6D280A50F8D9B09C1D9EC7BDD024154F8'
        'pins.txt' = '3DF1E0FACC4BC22983F789D8C340896DFED0A69B719FAD50C671186F0513B829'
    }
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('AeroDock-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $client = New-Object System.Net.WebClient
    try {
        Write-Host 'Downloading AeroDock 1.1.0...'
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
        foreach ($name in @($expected.Keys) + @('bin\AeroDock.ico','bin\AeroDock.exe','bin\pins.txt')) {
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
