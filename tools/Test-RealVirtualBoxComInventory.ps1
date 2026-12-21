$ErrorActionPreference = 'Stop'

if (-not [OperatingSystem]::IsWindows()) {
    throw 'Real VirtualBox COM type-library inspection requires Windows.'
}

$version = '7.2.24'
$revision = '175303'
$libraryId = 'd7569351-1750-46f0-936e-bd127d5bc264'
$sdkArchiveName = "VirtualBoxSDK-$version-$revision.zip"
$sdkArchiveSha256 = 'b9ec35a9a176e39de4f834e5beb7aa0ac550840fd7835783e21b4a97c5530cf7'
$xidlSha256 = '023c4153575e8059d3f83b218979ae81e8de78751c3c650304e768bbcdff14eb'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$generatorProject = Join-Path $repositoryRoot 'src/VirtualBox.Generator/VirtualBox.Generator.csproj'
$inspectorProject = Join-Path $repositoryRoot 'src/VirtualBox.ComInspector/VirtualBox.ComInspector.csproj'
$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) { [System.IO.Path]::GetTempPath() } else { $env:RUNNER_TEMP }
$reportPath = Join-Path $artifactRoot "virtualbox-$version-com-report.json"
$inventoryPath = Join-Path $artifactRoot "virtualbox-$version-com-inventory.json"
$interopPath = Join-Path $artifactRoot "virtualbox-$version-com-interop.g.cs"
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('VirtualBox-Com-Integration-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryRoot -Force | Out-Null

try {
    $sdkArchivePath = Join-Path $artifactRoot $sdkArchiveName
    $xidlPath = Join-Path $temporaryRoot 'VirtualBox.xidl'
    $manifestPath = Join-Path $temporaryRoot 'manifest.json'
    $sdkArchiveUri = "https://download.virtualbox.org/virtualbox/$version/$sdkArchiveName"
    $xidlUri = "https://raw.githubusercontent.com/VirtualBox/virtualbox/v$version/src/VBox/Main/idl/VirtualBox.xidl"

    if (-not (Test-Path -LiteralPath $sdkArchivePath)) {
        Write-Host "Downloading official VirtualBox $version SDK archive (15 MB)."
        Invoke-WebRequest -Uri $sdkArchiveUri -OutFile $sdkArchivePath -TimeoutSec 300
    }
    else {
        Write-Host "Using cached official VirtualBox $version SDK archive."
    }
    $actualSdkHash = (Get-FileHash -LiteralPath $sdkArchivePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualSdkHash -ne $sdkArchiveSha256) {
        throw "VirtualBox SDK SHA-256 mismatch: expected $sdkArchiveSha256, got $actualSdkHash."
    }

    Write-Host "Downloading matching VirtualBox $version XIDL source."
    Invoke-WebRequest -Uri $xidlUri -OutFile $xidlPath -TimeoutSec 180
    $actualXidlHash = (Get-FileHash -LiteralPath $xidlPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualXidlHash -ne $xidlSha256) {
        throw "VirtualBox XIDL SHA-256 mismatch: expected $xidlSha256, got $actualXidlHash."
    }

    & dotnet run --project $generatorProject --configuration Release --no-build -- discover --input $xidlPath --output $manifestPath --version $version
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $manifestPath)) {
        throw "XIDL discovery failed for VirtualBox $version."
    }

    $sdkRoot = Join-Path $temporaryRoot 'sdk'
    New-Item -ItemType Directory -Path $sdkRoot -Force | Out-Null
    Write-Host 'Extracting the checksum-verified SDK archive.'
    Expand-Archive -LiteralPath $sdkArchivePath -DestinationPath $sdkRoot -Force

    $typeLibrary = Get-ChildItem -LiteralPath $sdkRoot -Filter 'VirtualBox.tlb' -File -Recurse -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($null -eq $typeLibrary) {
        throw "VirtualBox.tlb was not found in the VirtualBox $version SDK archive."
    }

    Write-Host 'Inspecting the standalone COM type library directly (REGKIND_NONE).'
    & dotnet run --project $inspectorProject --configuration Release --no-build -- --file $typeLibrary.FullName --output $inventoryPath
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $inventoryPath)) {
        throw 'VirtualBox.ComInspector failed to produce a COM inventory.'
    }

    $inventory = Get-Content -LiteralPath $inventoryPath -Raw | ConvertFrom-Json
    if ($inventory.library.guid -ne $libraryId -or $inventory.library.majorVersion -ne 1 -or $inventory.library.minorVersion -ne 3) {
        throw 'The inspected COM inventory does not match the expected VirtualBox type-library identity/version.'
    }
    if (@($inventory.types | Where-Object typeKind -eq 'TKIND_COCLASS').Count -lt 4) {
        throw 'The inspected type library did not expose the expected VirtualBox coclass entries.'
    }

    Write-Host 'Reconciling the real COM inventory against the matching XIDL manifest.'
    $previousTrace = $env:VBOX_GENERATOR_TRACE
    $env:VBOX_GENERATOR_TRACE = '1'
    try {
        & dotnet run --project $generatorProject --configuration Release --no-build -- reconcile --xidl $manifestPath --com $inventoryPath --output $reportPath
        $reconcileExitCode = $LASTEXITCODE
    }
    finally {
        $env:VBOX_GENERATOR_TRACE = $previousTrace
    }
    if (-not (Test-Path -LiteralPath $reportPath)) {
        throw "The reconciliation command did not produce a report (exit code $reconcileExitCode)."
    }

    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if (-not $report.isCompatible) {
        Write-Host 'Real COM reconciliation diagnostics:'
        foreach ($diagnostic in $report.diagnostics) {
            Write-Host ("{0} [{1}] {2}" -f $diagnostic.code, $diagnostic.severity, $diagnostic.message)
        }
        throw "VirtualBox $version COM reconciliation is not yet compatible (exit code $reconcileExitCode)."
    }
    if ($reconcileExitCode -ne 0) {
        throw "Reconciliation reported compatibility but returned exit code $reconcileExitCode."
    }

    Write-Host 'Generating low-level COM interfaces from the reconciled type library.'
    & dotnet run --project $generatorProject --configuration Release --no-build -- interop --xidl $manifestPath --com $inventoryPath --reconciliation $reportPath --output $interopPath --namespace "VirtualBox.Interop.V7_2_24"
    $interopExitCode = $LASTEXITCODE
    if ($interopExitCode -ne 0 -or -not (Test-Path -LiteralPath $interopPath)) {
        throw "COM interop source generation failed (exit code $interopExitCode)."
    }
    $generatedSource = Get-Content -LiteralPath $interopPath -Raw
    if ($generatedSource.Length -lt 1000) {
        throw 'The generated COM interop source is unexpectedly small.'
    }
    $checkedInInteropPath = Join-Path $repositoryRoot 'src/VirtualBox.Interop/Generated/VirtualBox.ComInterfaces.7.2.24.g.cs'
    if (Test-Path -LiteralPath $checkedInInteropPath) {
        $generatedHash = (Get-FileHash -LiteralPath $interopPath -Algorithm SHA256).Hash.ToLowerInvariant()
        $checkedInHash = (Get-FileHash -LiteralPath $checkedInInteropPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($generatedHash -ne $checkedInHash) {
            throw 'The checked-in VirtualBox 7.2.24 COM interop source is out of date; regenerate it with the current XIDL and COM evidence.'
        }
    }

    $compileRoot = Join-Path $temporaryRoot 'interop-compile'
    New-Item -ItemType Directory -Path $compileRoot -Force | Out-Null
    Copy-Item -LiteralPath $interopPath -Destination (Join-Path $compileRoot 'VirtualBox.ComInterfaces.g.cs') -Force
    $compileProject = Join-Path $compileRoot 'GeneratedInterop.csproj'
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>netstandard2.0;net8.0</TargetFrameworks>
    <LangVersion>latest</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath $compileProject -Encoding UTF8
    Write-Host 'Compiling the complete generated COM interface surface.'
    & dotnet build $compileProject --configuration Release --nologo
    $interopCompileExitCode = $LASTEXITCODE
    if ($interopCompileExitCode -ne 0) {
        throw "Generated COM interop source did not compile (exit code $interopCompileExitCode)."
    }

    Write-Host "PASS: VirtualBox $version real COM type library reconciled and generated interop compiled."
    Write-Host "Report: $reportPath"
    Write-Host "Inventory: $inventoryPath"
    Write-Host "Interop source: $interopPath"
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        try {
            Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction Stop
        }
        catch {
            Write-Warning "Temporary SDK files could not be removed: $($_.Exception.Message)"
        }
    }
}
