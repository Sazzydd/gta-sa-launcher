# Builds a single self-contained Launcher.exe (win-x64). Requires .NET 8 SDK.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish
Write-Host ""
Write-Host "Done: $PSScriptRoot\publish\Launcher.exe"
