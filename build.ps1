param(
    [switch]$Launch
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$exeOut = Join-Path $root "TaskbarFrostEffect.exe"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    Write-Error "Could not find .NET Framework 4.x csc.exe at: $csc"
    exit 1
}

$running = Get-Process -Name "TaskbarFrostEffect" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping running TaskbarFrostEffect instance..."
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 600
}

$srcFiles = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $srcFiles -or $srcFiles.Count -eq 0) {
    Write-Error "No .cs files found under src\"
    exit 1
}

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /utf8output `
    "/out:$exeOut" `
    "/reference:$wpfDir\PresentationFramework.dll" `
    "/reference:$wpfDir\PresentationCore.dll" `
    "/reference:$wpfDir\WindowsBase.dll" `
    "/reference:$fxDir\System.Xaml.dll" `
    "/reference:$fxDir\System.Windows.Forms.dll" `
    "/reference:$fxDir\System.Drawing.dll" `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    Write-Error "Compilation failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

Write-Host "Build succeeded: $exeOut"
if ($Launch) {
    Start-Process -FilePath $exeOut
    Write-Host "Launched TaskbarFrostEffect.exe"
}