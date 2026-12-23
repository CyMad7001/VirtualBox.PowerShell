[CmdletBinding()]
param(
    [ValidateSet('6.1', '7.0', '7.1', '7.2')]
    [string]$ReleaseFamily = '7.2'
)

$ErrorActionPreference = 'Stop'

if (-not [OperatingSystem]::IsWindows()) {
    throw 'Real VirtualBox runtime integration requires Windows.'
}

$releases = @{
    '6.1' = @{ Version = '6.1.50'; Revision = '161033'; Sha256 = '7aa5429c84c76073a9c965d313ab6e68f2cdb30de00665e0becec2f89e61fc9f' }
    '7.0' = @{ Version = '7.0.20'; Revision = '163906'; Sha256 = 'fa3544162eee87b660999bd913f76ccb2e5a706928ef2c2e29811e4ac76fb166' }
    '7.1' = @{ Version = '7.1.8'; Revision = '168469'; Sha256 = 'f416694e26f260937cbc1c42d4e6050fd52a58152fe5bda69e0de204b34e81e3' }
    '7.2' = @{ Version = '7.2.24'; Revision = '175303'; Sha256 = '689ce8e01977ebbc083ff2b7ba330f827d96e4a2d571738ef7882edf2a454bb5' }
}
$release = $releases[$ReleaseFamily]
$version = $release.Version
$revision = $release.Revision
$installerSha256 = $release.Sha256
Write-Host "Selected VirtualBox $ReleaseFamily release family: $version (revision $revision)."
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
$previousApiVersion = $env:VBOX_INTEGRATION_API_VERSION
$previousLogFolder = $env:VBOX_INTEGRATION_LOG_FOLDER
$previousVmExecutionSkipReason = $env:VBOX_SKIP_VM_EXECUTION_REASON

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

    $hostInfo = (& $vboxManage list hostinfo 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "VBoxManage could not report host virtualization capabilities: $hostInfo"
    }
    $vmExecutionSkipReason = $null
    if ($hostInfo -match '(?im)^\s*Processor supports HW virtualization:\s*no\s*
    & $vboxManage createvm --name $machineName --register
    if ($LASTEXITCODE -ne 0) {
        throw 'VBoxManage could not create the integration-test VM.'
    }
    $machineRegistered = $true

    # Snapshot APIs require a machine with a normal attached medium. Keep this
    # disk inside the disposable VM folder so unregistervm --delete removes it.
    $machineInfo = & $vboxManage showvminfo $machineName --machinereadable
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not inspect the disposable VM.' }
    $settingsLine = $machineInfo | Where-Object { $_ -like 'CfgFile=*' } | Select-Object -First 1
    if (-not $settingsLine) { throw 'VBoxManage did not report the disposable VM settings path.' }
    $settingsPath = $settingsLine.Substring('CfgFile='.Length).Trim('"')
    $machineFolder = Split-Path -Parent $settingsPath
    $diskPath = Join-Path $machineFolder ($machineName + '.vdi')
    & $vboxManage createhd --filename $diskPath --size 64 --format VDI
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not create the disposable VM disk.' }
    & $vboxManage storagectl $machineName --name 'SATA Controller' --add sata --controller IntelAhci
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not add a SATA controller to the disposable VM.' }
    & $vboxManage storageattach $machineName --storagectl 'SATA Controller' --port 0 --device 0 --type hdd --medium $diskPath
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not attach the disposable VM disk.' }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = '1'
    $env:VBOX_INTEGRATION_MACHINE_NAME = $machineName
    $env:VBOX_INTEGRATION_API_VERSION = $version
    $env:VBOX_INTEGRATION_LOG_FOLDER = Join-Path $machineFolder 'Logs'
    $env:VBOX_SKIP_VM_EXECUTION_REASON = $vmExecutionSkipReason

    Write-Host 'Running the real COM runtime integration test.'
    & dotnet test $testProject --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~VirtualBoxRuntimeIntegrationTests' --results-directory $artifactRoot --logger 'trx;LogFileName=virtualbox-runtime-integration.trx'
    if ($LASTEXITCODE -ne 0) {
        throw "The real VirtualBox runtime integration test failed (exit code $LASTEXITCODE)."
    }

    # Exercise the shipped PowerShell entry point with the selected release
    # family as well as the underlying .NET runtime used by the xUnit test.
    $moduleManifest = Join-Path $repositoryRoot 'module/VirtualBox.PowerShell/VirtualBox.PowerShell.psd1'
    Import-Module $moduleManifest -Force
    $moduleConnection = $null
    try {
        $moduleConnection = Connect-VirtualBox -ApiVersion $version -NoDefault
        $moduleReportedVersion = (Get-VBoxVersion -Connection $moduleConnection).Version
        if ($moduleReportedVersion -notlike "$version*") {
            throw "Connect-VirtualBox selected '$moduleReportedVersion'; expected '$version'."
        }
        Write-Host "PASS: Connect-VirtualBox -ApiVersion selected VirtualBox $moduleReportedVersion."
    }
    finally {
        if ($null -ne $moduleConnection) { Disconnect-VirtualBox -Connection $moduleConnection }
        Remove-Module -Name 'VirtualBox.PowerShell' -Force -ErrorAction SilentlyContinue
    }

    Write-Host "PASS: VirtualBox $installedVersion runtime connection, root interfaces and machine wrapper verified."
}
finally {
    # Preserve the VM's own shutdown log and the owning headless process before
    # unregistervm attempts cleanup. These diagnostics distinguish an API lock
    # leak from a VBoxHeadless process which has not completed its shutdown.
    try {
        $processes = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='VBoxHeadless.exe'" -ErrorAction Stop |
            Select-Object ProcessId, ParentProcessId, ExecutablePath, CommandLine)
        $processJson = ConvertTo-Json -InputObject $processes -Depth 4
        Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Value $processJson -Encoding UTF8
    }
    catch {
        "Could not query VBoxHeadless processes: $($_.Exception.Message)" |
            Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Encoding UTF8
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        try {
            $machineInfo = & $vboxManage showvminfo $machineName --machinereadable 2>&1
            $machineInfo | Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
        catch {
            "Could not query VM state: $($_.Exception.Message)" |
                Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
    }

    if ($machineFolder -and (Test-Path -LiteralPath (Join-Path $machineFolder 'Logs'))) {
        $vmLogArtifact = Join-Path $artifactRoot 'virtualbox-runtime-vm-logs'
        New-Item -ItemType Directory -Path $vmLogArtifact -Force | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $machineFolder 'Logs') -Filter 'VBox.log*' -File -ErrorAction SilentlyContinue |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $vmLogArtifact -Force }
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        & $vboxManage unregistervm $machineName --delete
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Could not unregister the temporary VM '$machineName'."
        }
    }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = $previousRunFlag
    $env:VBOX_INTEGRATION_MACHINE_NAME = $previousMachineName
    $env:VBOX_INTEGRATION_API_VERSION = $previousApiVersion
    $env:VBOX_INTEGRATION_LOG_FOLDER = $previousLogFolder
    $env:VBOX_SKIP_VM_EXECUTION_REASON = $previousVmExecutionSkipReason
}
) {
        $vmExecutionSkipReason = 'VBoxManage reports that this CI host does not expose VT-x/AMD-V. VM execution tests are skipped; COM connection, machine, settings and snapshot checks still run.'
        Write-Warning $vmExecutionSkipReason
    }
    elseif ($hostInfo -match '(?im)^\s*Processor supports HW virtualization:\s*yes\s*
    & $vboxManage createvm --name $machineName --register
    if ($LASTEXITCODE -ne 0) {
        throw 'VBoxManage could not create the integration-test VM.'
    }
    $machineRegistered = $true

    # Snapshot APIs require a machine with a normal attached medium. Keep this
    # disk inside the disposable VM folder so unregistervm --delete removes it.
    $machineInfo = & $vboxManage showvminfo $machineName --machinereadable
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not inspect the disposable VM.' }
    $settingsLine = $machineInfo | Where-Object { $_ -like 'CfgFile=*' } | Select-Object -First 1
    if (-not $settingsLine) { throw 'VBoxManage did not report the disposable VM settings path.' }
    $settingsPath = $settingsLine.Substring('CfgFile='.Length).Trim('"')
    $machineFolder = Split-Path -Parent $settingsPath
    $diskPath = Join-Path $machineFolder ($machineName + '.vdi')
    & $vboxManage createhd --filename $diskPath --size 64 --format VDI
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not create the disposable VM disk.' }
    & $vboxManage storagectl $machineName --name 'SATA Controller' --add sata --controller IntelAhci
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not add a SATA controller to the disposable VM.' }
    & $vboxManage storageattach $machineName --storagectl 'SATA Controller' --port 0 --device 0 --type hdd --medium $diskPath
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not attach the disposable VM disk.' }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = '1'
    $env:VBOX_INTEGRATION_MACHINE_NAME = $machineName
    $env:VBOX_INTEGRATION_API_VERSION = $version
    $env:VBOX_INTEGRATION_LOG_FOLDER = Join-Path $machineFolder 'Logs'

    Write-Host 'Running the real COM runtime integration test.'
    & dotnet test $testProject --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~VirtualBoxRuntimeIntegrationTests' --results-directory $artifactRoot --logger 'trx;LogFileName=virtualbox-runtime-integration.trx'
    if ($LASTEXITCODE -ne 0) {
        throw "The real VirtualBox runtime integration test failed (exit code $LASTEXITCODE)."
    }

    # Exercise the shipped PowerShell entry point with the selected release
    # family as well as the underlying .NET runtime used by the xUnit test.
    $moduleManifest = Join-Path $repositoryRoot 'module/VirtualBox.PowerShell/VirtualBox.PowerShell.psd1'
    Import-Module $moduleManifest -Force
    $moduleConnection = $null
    try {
        $moduleConnection = Connect-VirtualBox -ApiVersion $version -NoDefault
        $moduleReportedVersion = (Get-VBoxVersion -Connection $moduleConnection).Version
        if ($moduleReportedVersion -notlike "$version*") {
            throw "Connect-VirtualBox selected '$moduleReportedVersion'; expected '$version'."
        }
        Write-Host "PASS: Connect-VirtualBox -ApiVersion selected VirtualBox $moduleReportedVersion."
    }
    finally {
        if ($null -ne $moduleConnection) { Disconnect-VirtualBox -Connection $moduleConnection }
        Remove-Module -Name 'VirtualBox.PowerShell' -Force -ErrorAction SilentlyContinue
    }

    Write-Host "PASS: VirtualBox $installedVersion runtime connection, root interfaces and machine wrapper verified."
}
finally {
    # Preserve the VM's own shutdown log and the owning headless process before
    # unregistervm attempts cleanup. These diagnostics distinguish an API lock
    # leak from a VBoxHeadless process which has not completed its shutdown.
    try {
        $processes = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='VBoxHeadless.exe'" -ErrorAction Stop |
            Select-Object ProcessId, ParentProcessId, ExecutablePath, CommandLine)
        $processJson = ConvertTo-Json -InputObject $processes -Depth 4
        Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Value $processJson -Encoding UTF8
    }
    catch {
        "Could not query VBoxHeadless processes: $($_.Exception.Message)" |
            Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Encoding UTF8
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        try {
            $machineInfo = & $vboxManage showvminfo $machineName --machinereadable 2>&1
            $machineInfo | Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
        catch {
            "Could not query VM state: $($_.Exception.Message)" |
                Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
    }

    if ($machineFolder -and (Test-Path -LiteralPath (Join-Path $machineFolder 'Logs'))) {
        $vmLogArtifact = Join-Path $artifactRoot 'virtualbox-runtime-vm-logs'
        New-Item -ItemType Directory -Path $vmLogArtifact -Force | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $machineFolder 'Logs') -Filter 'VBox.log*' -File -ErrorAction SilentlyContinue |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $vmLogArtifact -Force }
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        & $vboxManage unregistervm $machineName --delete
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Could not unregister the temporary VM '$machineName'."
        }
    }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = $previousRunFlag
    $env:VBOX_INTEGRATION_MACHINE_NAME = $previousMachineName
    $env:VBOX_INTEGRATION_API_VERSION = $previousApiVersion
    $env:VBOX_INTEGRATION_LOG_FOLDER = $previousLogFolder
}
) {
        Write-Host 'VirtualBox host reports hardware virtualization support; full VM lifecycle checks will run.'
    }
    else {
        Write-Warning 'VBoxManage hostinfo did not report hardware virtualization capability; VM launch will be attempted and any failure will remain a test failure.'
    }

    Write-Host "Creating a disposable, powered-off VM for runtime adapter verification: $machineName"
    & $vboxManage createvm --name $machineName --register
    if ($LASTEXITCODE -ne 0) {
        throw 'VBoxManage could not create the integration-test VM.'
    }
    $machineRegistered = $true

    # Snapshot APIs require a machine with a normal attached medium. Keep this
    # disk inside the disposable VM folder so unregistervm --delete removes it.
    $machineInfo = & $vboxManage showvminfo $machineName --machinereadable
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not inspect the disposable VM.' }
    $settingsLine = $machineInfo | Where-Object { $_ -like 'CfgFile=*' } | Select-Object -First 1
    if (-not $settingsLine) { throw 'VBoxManage did not report the disposable VM settings path.' }
    $settingsPath = $settingsLine.Substring('CfgFile='.Length).Trim('"')
    $machineFolder = Split-Path -Parent $settingsPath
    $diskPath = Join-Path $machineFolder ($machineName + '.vdi')
    & $vboxManage createhd --filename $diskPath --size 64 --format VDI
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not create the disposable VM disk.' }
    & $vboxManage storagectl $machineName --name 'SATA Controller' --add sata --controller IntelAhci
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not add a SATA controller to the disposable VM.' }
    & $vboxManage storageattach $machineName --storagectl 'SATA Controller' --port 0 --device 0 --type hdd --medium $diskPath
    if ($LASTEXITCODE -ne 0) { throw 'VBoxManage could not attach the disposable VM disk.' }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = '1'
    $env:VBOX_INTEGRATION_MACHINE_NAME = $machineName
    $env:VBOX_INTEGRATION_API_VERSION = $version
    $env:VBOX_INTEGRATION_LOG_FOLDER = Join-Path $machineFolder 'Logs'

    Write-Host 'Running the real COM runtime integration test.'
    & dotnet test $testProject --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~VirtualBoxRuntimeIntegrationTests' --results-directory $artifactRoot --logger 'trx;LogFileName=virtualbox-runtime-integration.trx'
    if ($LASTEXITCODE -ne 0) {
        throw "The real VirtualBox runtime integration test failed (exit code $LASTEXITCODE)."
    }

    # Exercise the shipped PowerShell entry point with the selected release
    # family as well as the underlying .NET runtime used by the xUnit test.
    $moduleManifest = Join-Path $repositoryRoot 'module/VirtualBox.PowerShell/VirtualBox.PowerShell.psd1'
    Import-Module $moduleManifest -Force
    $moduleConnection = $null
    try {
        $moduleConnection = Connect-VirtualBox -ApiVersion $version -NoDefault
        $moduleReportedVersion = (Get-VBoxVersion -Connection $moduleConnection).Version
        if ($moduleReportedVersion -notlike "$version*") {
            throw "Connect-VirtualBox selected '$moduleReportedVersion'; expected '$version'."
        }
        Write-Host "PASS: Connect-VirtualBox -ApiVersion selected VirtualBox $moduleReportedVersion."
    }
    finally {
        if ($null -ne $moduleConnection) { Disconnect-VirtualBox -Connection $moduleConnection }
        Remove-Module -Name 'VirtualBox.PowerShell' -Force -ErrorAction SilentlyContinue
    }

    Write-Host "PASS: VirtualBox $installedVersion runtime connection, root interfaces and machine wrapper verified."
}
finally {
    # Preserve the VM's own shutdown log and the owning headless process before
    # unregistervm attempts cleanup. These diagnostics distinguish an API lock
    # leak from a VBoxHeadless process which has not completed its shutdown.
    try {
        $processes = @(Get-CimInstance -ClassName Win32_Process -Filter "Name='VBoxHeadless.exe'" -ErrorAction Stop |
            Select-Object ProcessId, ParentProcessId, ExecutablePath, CommandLine)
        $processJson = ConvertTo-Json -InputObject $processes -Depth 4
        Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Value $processJson -Encoding UTF8
    }
    catch {
        "Could not query VBoxHeadless processes: $($_.Exception.Message)" |
            Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-processes.json') -Encoding UTF8
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        try {
            $machineInfo = & $vboxManage showvminfo $machineName --machinereadable 2>&1
            $machineInfo | Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
        catch {
            "Could not query VM state: $($_.Exception.Message)" |
                Set-Content -LiteralPath (Join-Path $artifactRoot 'virtualbox-runtime-machine-info.txt') -Encoding UTF8
        }
    }

    if ($machineFolder -and (Test-Path -LiteralPath (Join-Path $machineFolder 'Logs'))) {
        $vmLogArtifact = Join-Path $artifactRoot 'virtualbox-runtime-vm-logs'
        New-Item -ItemType Directory -Path $vmLogArtifact -Force | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $machineFolder 'Logs') -Filter 'VBox.log*' -File -ErrorAction SilentlyContinue |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $vmLogArtifact -Force }
    }

    if ($machineRegistered -and (Test-Path -LiteralPath $vboxManage)) {
        & $vboxManage unregistervm $machineName --delete
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Could not unregister the temporary VM '$machineName'."
        }
    }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = $previousRunFlag
    $env:VBOX_INTEGRATION_MACHINE_NAME = $previousMachineName
    $env:VBOX_INTEGRATION_API_VERSION = $previousApiVersion
    $env:VBOX_INTEGRATION_LOG_FOLDER = $previousLogFolder
}
