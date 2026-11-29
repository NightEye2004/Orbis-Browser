#requires -Version 5.1
[CmdletBinding()]
param([string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $root

Write-Host '=== Publish (self-contained, unpackaged) ===' -ForegroundColor Cyan
dotnet publish -c $Configuration -r win-x64 --self-contained true -o "$root\publish\win-x64"

Write-Host "Output: $root\publish\win-x64" -ForegroundColor Green
Write-Host 'Signing (Phase 4 packaging) is out of scope here; sign the produced binaries with your certificate.' -ForegroundColor Yellow