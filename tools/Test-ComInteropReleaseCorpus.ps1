$ErrorActionPreference = 'Stop'

if (-not [OperatingSystem]::IsWindows()) {
    throw 'Real VirtualBox COM type-library inspection requires Windows.'
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$generatorProject = Join-Path $repositoryRoot 'src/VirtualBox.Generator/VirtualBox.Generator.csproj'
$inspectorProject = Join-Path $repositoryRoot 'src/VirtualBox.ComInspector/VirtualBox.ComInspector.csproj'
$runnerTemp = if ([string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) { [System.IO.Path]::GetTempPath() } else { $env:RUNNER_TEMP }
$artifactRoot = $runnerTemp
$sdkCacheRoot = Join-Path $runnerTemp 'virtualbox-sdk-cache'
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('VirtualBox-Com-Release-Corpus-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $sdkCacheRoot -Force | Out-Null
New-Item -ItemType Directory -Path $temporaryRoot -Force | Out-Null

$releases = @(
    [pscustomobject]@{ Version = '6.1.4'; Revision = '136177'; XidlSha256 = '19463d9fd26bde03585dc2d36bbe5519d4af06b7313d3d3d6451d75a0c679b49'; SdkSha256 = '755d07a510574940ad6b664fa63fb7fa4b752d121f7decb76cc8e7fa77ba9718' },
    [pscustomobject]@{ Version = '7.0.6'; Revision = '155176'; XidlSha256 = '0c89e1d4f1232663e73937bfe674de0cdcc5215ac0bfa9284451b4cab46c345d'; SdkSha256 = 'adf8095a0f4ae1a195de841f0354d1fbae6a2b7b577a4fa1e59c0848ddcf2ae4' },
    [pscustomobject]@{ Version = '7.1.8'; Revision = '168469'; XidlSha256 = '10172e9509f47ced75536c84b25b1ebcc9b0509b10d8c5bdfc2007381e6c2a49'; SdkSha256 = 'b7cbff74970b7558fefd64e402b599bbfce0b32c74b657d0f4937bbbe5336e11' },
    [pscustomobject]@{ Version = '7.2.4'; Revision = '170995'; XidlSha256 = 'a32df9bce202516583ebebb189e3609ffe40ae3753153e0da2d46f2b6fb0f567'; SdkSha256 = 'da755498b14d9a9c5e5885ea6f3e8ca581af2a1bcb18b91895637eefa17f71b4' },
    [pscustomobject]@{ Version = '7.2.24'; Revision = '175303'; XidlSha256 = '023c4153575e8059d3f83b218979ae81e8de78751c3c650304e768bbcdff14eb'; SdkSha256 = 'b9ec35a9a176e39de4f834e5beb7aa0ac550840fd7835783e21b4a97c5530cf7' }
)

$compileRoot = Join-Path $temporaryRoot 'interop-compile'
New-Item -ItemType Directory -Path $compileRoot -Force | Out-Null
$compileFiles = [System.Collections.Generic.List[string]]::new()
$results = [System.Collections.Generic.List[object]]::new()

try {
    foreach ($release in $releases) {
        $version = $release.Version
        $releaseRoot = Join-Path $temporaryRoot $version
        New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null
        $sdkArchiveName = "VirtualBoxSDK-$version-$($release.Revision).zip"
        $sdkArchivePath = Join-Path $sdkCacheRoot $sdkArchiveName
        $sdkArchiveUri = "https://download.virtualbox.org/virtualbox/$version/$sdkArchiveName"
        $xidlPath = Join-Path $releaseRoot 'VirtualBox.xidl'
        $xidlUri = "https://raw.githubusercontent.com/VirtualBox/virtualbox/v$version/src/VBox/Main/idl/VirtualBox.xidl"
        $manifestPath = Join-Path $releaseRoot 'manifest.json'
        $sdkRoot = Join-Path $releaseRoot 'sdk'
        $inventoryPath = Join-Path $artifactRoot "virtualbox-$version-com-inventory.json"
        $reportPath = Join-Path $artifactRoot "virtualbox-$version-com-report.json"
        $interopPath = Join-Path $artifactRoot "virtualbox-$version-com-interop.g.cs"
        $namespace = 'VirtualBox.Interop.V' + $version.Replace('.', '_')

        Write-Host "=== VirtualBox ${version}: verified SDK and XIDL ==="
        if (Test-Path -LiteralPath $sdkArchivePath) {
            $cachedHash = (Get-FileHash -LiteralPath $sdkArchivePath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($cachedHash -ne $release.SdkSha256) {
                Remove-Item -LiteralPath $sdkArchivePath -Force
            }
        }
        if (-not (Test-Path -LiteralPath $sdkArchivePath)) {
            Write-Host "Downloading official SDK archive $sdkArchiveName"
            Invoke-WebRequest -Uri $sdkArchiveUri -OutFile $sdkArchivePath -TimeoutSec 300
        }
        $actualSdkHash = (Get-FileHash -LiteralPath $sdkArchivePath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualSdkHash -ne $release.SdkSha256) {
            throw "VirtualBox ${version} SDK SHA-256 mismatch: expected $($release.SdkSha256), got $actualSdkHash."
        }

        Invoke-WebRequest -Uri $xidlUri -OutFile $xidlPath -TimeoutSec 180
        $actualXidlHash = (Get-FileHash -LiteralPath $xidlPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualXidlHash -ne $release.XidlSha256) {
            throw "VirtualBox ${version} XIDL SHA-256 mismatch: expected $($release.XidlSha256), got $actualXidlHash."
        }

        & dotnet run --project $generatorProject --configuration Release --no-build -- discover --input $xidlPath --output $manifestPath --version $version
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $manifestPath)) {
            throw "XIDL discovery failed for VirtualBox ${version}."
        }
        $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

        Expand-Archive -LiteralPath $sdkArchivePath -DestinationPath $sdkRoot -Force
        $preferredTypeLibraryPaths = @(
            (Join-Path $sdkRoot 'sdk/bindings/mscom/lib/VirtualBox.tlb'),
            (Join-Path $sdkRoot 'sdk/installer/VirtualBox.tlb')
        )
        $typeLibrary = $null
        foreach ($candidate in $preferredTypeLibraryPaths) {
            if (Test-Path -LiteralPath $candidate) {
                $typeLibrary = Get-Item -LiteralPath $candidate
                break
            }
        }
        if ($null -eq $typeLibrary) {
            $typeLibrary = Get-ChildItem -LiteralPath $sdkRoot -Filter 'VirtualBox.tlb' -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        }
        if ($null -eq $typeLibrary) { throw "VirtualBox.tlb was not found in SDK archive for ${version}." }

        & dotnet run --project $inspectorProject --configuration Release --no-build -- --file $typeLibrary.FullName --output $inventoryPath
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $inventoryPath)) {
            throw "COM inventory failed for VirtualBox ${version}."
        }
        $inventory = Get-Content -LiteralPath $inventoryPath -Raw | ConvertFrom-Json
        if ($inventory.library.guid -ne 'd7569351-1750-46f0-936e-bd127d5bc264' -or $inventory.library.majorVersion -ne 1 -or $inventory.library.minorVersion -ne 3) {
            throw "The inspected VirtualBox ${version} type library identity/version is unexpected."
        }
        $virtualBoxCoclass = $inventory.types | Where-Object { $_.typeKind -eq 'TKIND_COCLASS' -and $_.name -eq 'VirtualBox' } | Select-Object -First 1
        if ($null -eq $virtualBoxCoclass) {
            throw "The inspected VirtualBox ${version} type library did not expose the VirtualBox coclass."
        }

        $previousTrace = $env:VBOX_GENERATOR_TRACE
        $env:VBOX_GENERATOR_TRACE = '1'
        try {
            & dotnet run --project $generatorProject --configuration Release --no-build -- reconcile --xidl $manifestPath --com $inventoryPath --output $reportPath
            $reconcileExitCode = $LASTEXITCODE
        }
        finally { $env:VBOX_GENERATOR_TRACE = $previousTrace }
        if (-not (Test-Path -LiteralPath $reportPath)) { throw "No reconciliation report was produced for $version (exit code $reconcileExitCode)." }
        $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        if (-not $report.isCompatible) {
            Write-Host "VirtualBox $version reconciliation diagnostics:"
            foreach ($diagnostic in $report.diagnostics) {
                Write-Host ("{0} [{1}] {2}" -f $diagnostic.code, $diagnostic.severity, $diagnostic.message)
            }
            throw "VirtualBox ${version} COM reconciliation is not compatible (exit code $reconcileExitCode)."
        }
        if ($reconcileExitCode -ne 0) { throw "VirtualBox ${version} reconciliation returned exit code $reconcileExitCode despite a compatible report." }

        & dotnet run --project $generatorProject --configuration Release --no-build -- interop --xidl $manifestPath --com $inventoryPath --reconciliation $reportPath --output $interopPath --namespace $namespace
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $interopPath)) { throw "COM interop generation failed for VirtualBox ${version}." }
        if ((Get-Item -LiteralPath $interopPath).Length -lt 1000) { throw "Generated COM source for VirtualBox ${version} is unexpectedly small." }

        $checkedInPath = Join-Path $repositoryRoot "src/VirtualBox.Interop/Generated/VirtualBox.ComInterfaces.${version}.g.cs"
        if (Test-Path -LiteralPath $checkedInPath) {
            $generatedHash = (Get-FileHash -LiteralPath $interopPath -Algorithm SHA256).Hash.ToLowerInvariant()
            $checkedInHash = (Get-FileHash -LiteralPath $checkedInPath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($generatedHash -ne $checkedInHash) { throw "Checked-in VirtualBox ${version} interop source is out of date." }
        }
        else {
            Write-Warning "No checked-in source exists yet for VirtualBox ${version}; the generated artifact will be available for review."
        }

        $compileFileName = "VirtualBox.ComInterfaces.${version}.g.cs"
        Copy-Item -LiteralPath $interopPath -Destination (Join-Path $compileRoot $compileFileName) -Force
        $compileFiles.Add($compileFileName)
        $results.Add([pscustomobject]@{
            Version = $version
            LibraryId = $inventory.library.guid
            LibraryVersion = "$($inventory.library.majorVersion).$($inventory.library.minorVersion)"
            XidlInterfaceCount = @($manifest.interfaces).Count
            CoclassCount = @($inventory.types | Where-Object typeKind -eq 'TKIND_COCLASS').Count
            Compatible = [bool]$report.isCompatible
            GeneratedSourceSha256 = (Get-FileHash -LiteralPath $interopPath -Algorithm SHA256).Hash.ToLowerInvariant()
        })
        Write-Host "PASS VirtualBox ${version}: COM reconciliation compatible; versioned source generated."
    }

    $compileItems = ($compileFiles | ForEach-Object { "    <Compile Include=`"$_`" />" }) -join "`n"
    $compileProjectPath = Join-Path $compileRoot 'GeneratedInterop.csproj'
    $compileProject = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>netstandard2.0;net8.0</TargetFrameworks>
    <LangVersion>latest</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
$compileItems
  </ItemGroup>
</Project>
"@
    Set-Content -LiteralPath $compileProjectPath -Value $compileProject -Encoding UTF8
    Write-Host 'Compiling all five versioned COM interface surfaces for netstandard2.0 and net8.0.'
    & dotnet build $compileProjectPath --configuration Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'The combined multi-version COM interop surface did not compile.' }

    $summaryPath = Join-Path $artifactRoot 'virtualbox-com-release-corpus.json'
    $results | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    Write-Host "PASS: validated and compiled $($results.Count) pinned VirtualBox COM release type libraries."
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        try { Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction Stop }
        catch { Write-Warning "Temporary COM corpus files could not be removed: $($_.Exception.Message)" }
    }
}
