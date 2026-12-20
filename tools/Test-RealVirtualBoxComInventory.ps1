$ErrorActionPreference = 'Stop'

if (-not [OperatingSystem]::IsWindows()) {
    throw 'Real VirtualBox COM type-library inspection requires Windows.'
}

$version = '7.2.24'
$revision = '175303'
$libraryId = 'd7569351-1750-46f0-936e-bd127d5bc264'
$installerName = "VirtualBox-$version-$revision-Win.exe"
$installerSha256 = '689ce8e01977ebbc083ff2b7ba330f827d96e4a2d571738ef7882edf2a454bb5'
$xidlSha256 = '023c4153575e8059d3f83b218979ae81e8de78751c3c650304e768bbcdff14eb'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$generatorProject = Join-Path $repositoryRoot 'src/VirtualBox.Generator/VirtualBox.Generator.csproj'
$inspectorProject = Join-Path $repositoryRoot 'src/VirtualBox.ComInspector/VirtualBox.ComInspector.csproj'
$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) { [System.IO.Path]::GetTempPath() } else { $env:RUNNER_TEMP }
$reportPath = Join-Path $artifactRoot "virtualbox-$version-com-report.json"
$inventoryPath = Join-Path $artifactRoot "virtualbox-$version-com-inventory.json"
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('VirtualBox-Com-Integration-' + [guid]::NewGuid().ToString('N'))
$extractRoot = Join-Path $temporaryRoot 'extract'
New-Item -ItemType Directory -Path $extractRoot -Force | Out-Null

try {
    $installerPath = Join-Path $artifactRoot $installerName
    $xidlPath = Join-Path $temporaryRoot 'VirtualBox.xidl'
    $manifestPath = Join-Path $temporaryRoot 'manifest.json'
    $installerUri = "https://download.virtualbox.org/virtualbox/$version/$installerName"
    $xidlUri = "https://raw.githubusercontent.com/VirtualBox/virtualbox/v$version/src/VBox/Main/idl/VirtualBox.xidl"

    if (-not (Test-Path -LiteralPath $installerPath)) {
        Write-Host "Downloading official VirtualBox $version Windows installer."
        Invoke-WebRequest -Uri $installerUri -OutFile $installerPath -TimeoutSec 900
    }
    else {
        Write-Host "Using cached official VirtualBox $version Windows installer."
    }
    $actualInstallerHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualInstallerHash -ne $installerSha256) {
        throw "VirtualBox installer SHA-256 mismatch: expected $installerSha256, got $actualInstallerHash."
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

    Write-Host 'Extracting the official installer to a temporary directory.'
    $previousTemp = $env:TEMP
    $previousTmp = $env:TMP
    try {
        $env:TEMP = $extractRoot
        $env:TMP = $extractRoot
        $extractProcess = Start-Process -FilePath $installerPath -ArgumentList @('-extract', '-path', $extractRoot) -WorkingDirectory $extractRoot -PassThru
        if (-not $extractProcess.WaitForExit(300000)) {
            Stop-Process -Id $extractProcess.Id -Force -ErrorAction SilentlyContinue
            throw 'VirtualBox installer extraction exceeded the five-minute timeout.'
        }
        $extractProcess.Refresh()
        Write-Host "VirtualBox installer extraction exit code: $($extractProcess.ExitCode)."
        if ($extractProcess.ExitCode -ne 0) {
            throw "VirtualBox installer extraction failed with exit code $($extractProcess.ExitCode)."
        }
    }
    finally {
        $env:TEMP = $previousTemp
        $env:TMP = $previousTmp
    }

    $msiSearchRoots = @($extractRoot, (Join-Path $env:LOCALAPPDATA 'Temp')) | Select-Object -Unique
    $msi = $null
    foreach ($searchRoot in $msiSearchRoots) {
        if (Test-Path -LiteralPath $searchRoot) {
            $msi = Get-ChildItem -LiteralPath $searchRoot -Filter 'VirtualBox*.msi' -File -Recurse -ErrorAction SilentlyContinue |
                Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($null -ne $msi) { break }
        }
    }
    if ($null -eq $msi) {
        $extractedFiles = if (Test-Path -LiteralPath $extractRoot) {
            (Get-ChildItem -LiteralPath $extractRoot -File -Recurse -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName) -join [Environment]::NewLine
        } else { '<extract directory missing>' }
        throw "No VirtualBox MSI was found. Searched: $($msiSearchRoots -join ', '). Files under extract root: $extractedFiles"
    }
    Write-Host "Found extracted MSI: $($msi.FullName)"

    $payloadRoot = Join-Path $temporaryRoot 'payload'
    New-Item -ItemType Directory -Path $payloadRoot -Force | Out-Null
    Write-Host 'Extracting the MSI payload without installing or registering VirtualBox.'
    $msiArguments = "/a `"$($msi.FullName)`" /qn TARGETDIR=`"$payloadRoot`" REBOOT=ReallySuppress"
    $extractPayload = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32/msiexec.exe') -ArgumentList $msiArguments -PassThru
    if (-not $extractPayload.WaitForExit(600000)) {
        Stop-Process -Id $extractPayload.Id -Force -ErrorAction SilentlyContinue
        throw 'VirtualBox MSI administrative extraction exceeded the ten-minute timeout.'
    }
    $extractPayload.Refresh()
    if ($extractPayload.ExitCode -ne 0) {
        throw "VirtualBox MSI administrative extraction failed with exit code $($extractPayload.ExitCode)."
    }

    $vboxC = Get-ChildItem -LiteralPath $payloadRoot -Filter 'VBoxC.dll' -File -Recurse -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($null -eq $vboxC) {
        throw "VBoxC.dll was not found in the extracted VirtualBox $version main-binary payload."
    }

    Write-Host 'Inspecting the embedded COM type library directly from VBoxC.dll (REGKIND_NONE).'
    & dotnet run --project $inspectorProject --configuration Release --no-build -- --file $vboxC.FullName --output $inventoryPath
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
    & dotnet run --project $generatorProject --configuration Release --no-build -- reconcile --xidl $manifestPath --com $inventoryPath --output $reportPath
    $reconcileExitCode = $LASTEXITCODE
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

    Write-Host "PASS: VirtualBox $version real COM type library reconciled successfully."
    Write-Host "Report: $reportPath"
    Write-Host "Inventory: $inventoryPath"
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        try {
            Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction Stop
        }
        catch {
            Write-Warning "Temporary installer files could not be removed: $($_.Exception.Message)"
        }
    }
}
