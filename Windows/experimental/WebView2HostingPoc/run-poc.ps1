#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $root

Write-Host '=== Checking .NET SDK ===' -ForegroundColor Cyan
dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not (dotnet --list-sdks)) {
    Write-Warning 'No .NET SDK found. Install .NET 10 SDK and re-run.'
    exit 1
}

Write-Host '=== Build ===' -ForegroundColor Cyan
dotnet build -c $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

Write-Host '=== Run ===' -ForegroundColor Cyan
dotnet run --project src/WebView2HostingPoc -c $Configuration