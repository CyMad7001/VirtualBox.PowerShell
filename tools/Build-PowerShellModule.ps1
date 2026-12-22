[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$runtimeProject = Join-Path $repositoryRoot 'src/VirtualBox.Runtime/VirtualBox.Runtime.csproj'
$moduleRoot = Join-Path $repositoryRoot 'module/VirtualBox.PowerShell'
$libraryRoot = Join-Path $moduleRoot 'lib/netstandard2.0'

Write-Host "Building VirtualBox runtime for netstandard2.0 ($Configuration)."
& dotnet build $runtimeProject --configuration $Configuration --framework netstandard2.0 --no-restore
if ($LASTEXITCODE -ne 0) { throw "Runtime build failed with exit code $LASTEXITCODE." }

New-Item -ItemType Directory -Path $libraryRoot -Force | Out-Null
$interopAssembly = Join-Path $repositoryRoot "src/VirtualBox.Interop/bin/$Configuration/netstandard2.0/VirtualBox.Interop.dll"
$runtimeAssembly = Join-Path $repositoryRoot "src/VirtualBox.Runtime/bin/$Configuration/netstandard2.0/VirtualBox.Runtime.dll"
foreach ($assembly in @($interopAssembly, $runtimeAssembly)) {
    if (-not (Test-Path -LiteralPath $assembly -PathType Leaf)) { throw "Expected build output was not produced: $assembly" }
    Copy-Item -LiteralPath $assembly -Destination $libraryRoot -Force
}

Write-Host "PowerShell module payload created at $moduleRoot."
Get-ChildItem -LiteralPath $libraryRoot -File | Select-Object Name, Length
