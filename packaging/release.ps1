[CmdletBinding()]
param(
    [string]$DotNet = 'dotnet',
    [string]$MakeNsis = 'makensis'
)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
    $version = ([xml](Get-Content -Raw MonitorSurround.csproj)).Project.PropertyGroup.Version
    $out = Join-Path $PWD 'artifacts'
    $publish = Join-Path $out 'publish'
    $setup = Join-Path $out 'MonitorSurround-Setup-x64.exe'
    $portable = Join-Path $out 'MonitorSurround-Portable-x64.zip'

    & npm.cmd ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE) { throw 'npm ci failed.' }
    & $DotNet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true -p:TreatWarningsAsErrors=true
    if ($LASTEXITCODE) { throw 'Regression tests failed.' }
    & $DotNet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o $publish
    if ($LASTEXITCODE) { throw 'Release publish failed.' }

    $exe = Get-Item -LiteralPath (Join-Path $publish 'MonitorSurround.exe')
    $notices = Get-Item -LiteralPath (Join-Path $publish 'THIRD-PARTY-NOTICES.txt')
    if ($exe.VersionInfo.FileVersion -ne "$version.0") { throw 'App version mismatch.' }
    Compress-Archive -LiteralPath $exe.FullName, $notices.FullName -DestinationPath $portable -Force
    & $MakeNsis /INPUTCHARSET UTF8 /WX /V2 "/DVERSION=$version" packaging/MonitorSurround.nsi
    if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
    if ((Get-Item $setup).VersionInfo.ProductVersion -ne $version) { throw 'Installer version mismatch.' }

    $sums = foreach ($file in $setup, $portable) {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
    }
    $sums | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding ASCII
    $sums
}
finally {
    Pop-Location
}
