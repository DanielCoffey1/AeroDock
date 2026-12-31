$ErrorActionPreference = 'Stop'
$installer = Join-Path (Split-Path -Parent $PSScriptRoot) 'install.ps1'

# Evaluate just the install decision. Never start the app or change the desktop.
$errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($installer,[ref]$null,[ref]$errors)
if ($errors) {throw $errors[0]}
$rules = $ast.EndBlock.Statements | Where-Object {
    $_ -is [Management.Automation.Language.AssignmentStatementAst] -and
    $_.Left.Extent.Text -in '$firstInstall','$useTheme'
}
if ($rules.Count -ne 2) {throw 'Missing installer theme decision.'}
$decision = [scriptblock]::Create(($rules.Extent.Text -join [Environment]::NewLine) + [Environment]::NewLine + '$useTheme')

function Assert-ThemeDecision([string]$Case,[bool]$Expected,[switch]$ApplyTheme,[switch]$KeepTheme) {
    $actual = & $decision
    if ($actual -ne $Expected) {throw "$Case expected theme=$Expected, got $actual"}
    Write-Host "Passed $Case"
}

# Represent both the executable and the registration with temporary files.
$dest = Join-Path ([IO.Path]::GetTempPath()) ('AeroDockThemeTest-' + [guid]::NewGuid().ToString('N'))
$exe = Join-Path $dest 'AeroDock.exe'
$key = Join-Path $dest 'registration'
$theme = Join-Path $dest 'Twilight'
$backup = Join-Path $theme 'Previous.txt'
try {
    [IO.Directory]::CreateDirectory($theme) | Out-Null
    Assert-ThemeDecision 'New installation' $true
    Assert-ThemeDecision 'New installation with opt-out' $false -KeepTheme
    [IO.File]::WriteAllText($backup,'original')
    Assert-ThemeDecision 'Reinstall with retained backup' $true
    Assert-ThemeDecision 'Reinstall with opt-out' $false -KeepTheme
    [IO.File]::WriteAllText($key,'registered')
    Assert-ThemeDecision 'Repair missing executable' $false
    [IO.File]::WriteAllText($exe,'installed')
    Assert-ThemeDecision 'Upgrade' $false
    Assert-ThemeDecision 'Explicit reapply' $true -ApplyTheme
    Assert-ThemeDecision 'Opt-out takes precedence' $false -KeepTheme -ApplyTheme
    [IO.File]::Delete($backup)
    Assert-ThemeDecision 'Upgrade without a backup' $false
    [IO.File]::Delete($key)
    Assert-ThemeDecision 'Repair missing registration' $false
} finally {
    foreach ($file in $backup,$key,$exe) {[IO.File]::Delete($file)}
    foreach ($dir in $theme,$dest) {if ([IO.Directory]::Exists($dir)) {[IO.Directory]::Delete($dir)}}
}
