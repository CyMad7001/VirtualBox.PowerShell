$ErrorActionPreference = 'Stop'

if (-not [OperatingSystem]::IsWindows()) {
    throw 'Real VirtualBox runtime integration requires Windows.'
}

$version = '7.2.24'
$revision = '175303'
$installerSha256 = '689ce8e01977ebbc083ff2b7ba330f827d96e4a2d571738ef7882edf2a454bb5'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$testProject = Join-Path $repositoryRoot 'tests/VirtualBox.Generator.Tests/VirtualBox.Generator.Tests.csproj'
$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) { [System.IO.Path]::GetTempPath() } else { $env:RUNNER_TEMP }
$installerName = "VirtualBox-$version-$revision-Win.exe"
$installerPath = Join-Path $artifactRoot $installerName
$installerUri = "https://download.virtualbox.org/virtualbox/$version/$installerName"
$msiLogPath = Join-Path $artifactRoot 'virtualbox-msi-install.log'
$vboxManage = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Oracle/VirtualBox/VBoxManage.exe'
$machineName = "VirtualBox.PowerShell.Integration.$([guid]::NewGuid().ToString('N'))"
$machineRegistered = $false

$previousRunFlag = $env:VBOX_RUN_REAL_COM_INTEGRATION
$previousMachineName = $env:VBOX_INTEGRATION_MACHINE_NAME

try {
    if (-not (Test-Path -LiteralPath $installerPath)) {
        Write-Host "Downloading the official VirtualBox $version Windows installer."
        Invoke-WebRequest -Uri $installerUri -OutFile $installerPath -TimeoutSec 600
    }

    $actualHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $installerSha256) {
        throw "VirtualBox installer SHA-256 mismatch: expected $installerSha256, got $actualHash."
    }

    Write-Host 'Extracting the MSI payload using the documented VirtualBox -extract switch.'
    $extractProcess = Start-Process -FilePath $installerPath -ArgumentList '-extract' -PassThru
    $searchRoots = @($env:TEMP, (Join-Path $env:LOCALAPPDATA 'Temp'), $artifactRoot) |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path -LiteralPath $_) } |
        Select-Object -Unique
    $msi = $null
    $extractDeadline = [DateTime]::UtcNow.AddMinutes(3)

    while ([DateTime]::UtcNow -lt $extractDeadline) {
        $candidates = Get-ChildItem -Path $searchRoots -Filter "VirtualBox*$version*.msi" -File -Recurse -ErrorAction SilentlyContinue |
            Sort-Object Length -Descending
        $candidate = $candidates | Where-Object { $_.Name -like '*amd64*.msi' } | Select-Object -First 1
        if (-not $candidate) {
            $candidate = $candidates | Select-Object -First 1
        }

        if ($candidate) {
            $firstLength = (Get-Item -LiteralPath $candidate.FullName).Length
            Start-Sleep -Seconds 2
            $secondLength = (Get-Item -LiteralPath $candidate.FullName).Length
            if ($firstLength -gt 1MB -and $firstLength -eq $secondLength) {
                $msi = Get-Item -LiteralPath $candidate.FullName
                break
            }
        }

        if ($extractProcess.HasExited) {
            break
        }
        Start-Sleep -Seconds 2
    }

    if (-not $msi) {
        if (-not $extractProcess.HasExited) {
            try { $extractProcess.Kill() } catch { }
            $extractProcess.WaitForExit(10000) | Out-Null
        }
        throw 'The VirtualBox -extract process did not produce a version-matched MSI payload within three minutes.'
    }

    if (-not $extractProcess.HasExited) {
        try { $extractProcess.CloseMainWindow() | Out-Null } catch { }
        if (-not $extractProcess.WaitForExit(5000)) {
            try { $extractProcess.Kill() } catch { }
            $extractProcess.WaitForExit(10000) | Out-Null
        }
    }

    Write-Host "Installing the extracted MSI: $($msi.FullName)"
    $msiArguments = '/i "{0}" ADDLOCAL=VBoxApplication VBOX_START=0 VBOX_INSTALLDESKTOPSHORTCUT=0 VBOX_INSTALLQUICKLAUNCHSHORTCUT=0 VBOX_REGISTERFILEEXTENSIONS=0 /qn /norestart /l*v "{1}"' -f $msi.FullName, $msiLogPath
    $installerProcess = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32/msiexec.exe') -ArgumentList $msiArguments -PassThru
    if (-not $installerProcess.WaitForExit(600000)) {
        try { $installerProcess.Kill() } catch { }
        throw "Windows Installer did not finish within ten minutes. Log: $msiLogPath"
    }
    $installerProcess.Refresh()
    if ($installerProcess.ExitCode -notin @(0, 3010)) {
        $tail = if (Test-Path -LiteralPath $msiLogPath) { (Get-Content -LiteralPath $msiLogPath -Tail 50) -join [Environment]::NewLine } else { 'No MSI log was created.' }
        throw ("VirtualBox installation failed with exit code {0}.{1}{2}" -f $installerProcess.ExitCode, [Environment]::NewLine, $tail)
    }

    if (-not (Test-Path -LiteralPath $vboxManage)) {
        throw "VBoxManage was not found at the expected installation path: $vboxManage"
    }

    $installedVersion = (& $vboxManage --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $installedVersion -notlike "$version*") {
        throw "Expected VirtualBox $version but VBoxManage reported '$installedVersion'."
    }

    Write-Host "Creating a disposable, powered-off VM for runtime adapter verification: $machineName"
    & $vboxManage createvm --name $machineName --register
    if ($LASTEXITCODE -ne 0) {
        throw 'VBoxManage could not create the integration-test VM.'
    }
    $machineRegistered = $true

    $env:VBOX_RUN_REAL_COM_INTEGRATION = '1'
    $env:VBOX_INTEGRATION_MACHINE_NAME = $machineName

    Write-Host 'Running the real COM runtime integration test.'
    & dotnet test $testProject --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~VirtualBoxRuntimeIntegrationTests' --results-directory $artifactRoot --logger 'trx;LogFileName=virtualbox-runtime-integration.trx'
    if ($LASTEXITCODE -ne 0) {
        throw "The real VirtualBox runtime integration test failed (exit code $LASTEXITCODE)."
    }

    Write-Host "PASS: VirtualBox $installedVersion runtime connection, root interfaces and machine wrapper verified."
}
finally {
    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        & $vboxManage unregistervm $machineName --delete
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Could not unregister the temporary VM '$machineName'."
        }
    }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = $previousRunFlag
    $env:VBOX_INTEGRATION_MACHINE_NAME = $previousMachineName
}
