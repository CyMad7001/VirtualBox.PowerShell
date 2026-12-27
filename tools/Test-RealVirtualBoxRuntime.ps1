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
$previousEncryptionRunFlag = $env:VBOX_RUN_ENCRYPTION_INTEGRATION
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

    $extensionPackInfo = (& $vboxManage list extpacks 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "VBoxManage could not list extension packs: $extensionPackInfo"
    }
    if ($extensionPackInfo -match '(?im)^\s*Extension Packs:\s*0\s*$') {
        $env:VBOX_RUN_ENCRYPTION_INTEGRATION = '0'
        Write-Warning 'No VirtualBox extension pack is installed; encrypted machine creation integration will be statically skipped. Contract and secure-BSTR tests still run.'
    }
    else {
        $env:VBOX_RUN_ENCRYPTION_INTEGRATION = '1'
        Write-Host 'A VirtualBox extension pack is installed; encrypted machine creation integration will run and any missing cryptographic module will fail visibly.'
    }

    $hostInfo = (& $vboxManage list hostinfo 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "VBoxManage could not report host virtualization capabilities: $hostInfo"
    }
    $vmExecutionSkipReason = $null
    if ($hostInfo -match '(?im)^\s*Processor supports HW virtualization:\s*no\s*$') {
        Write-Warning 'VBoxManage hostinfo reports no VT-x/AMD-V, but this is informational only; the actual headless VM start preflight will determine whether execution is possible.'
    }
    elseif ($hostInfo -match '(?im)^\s*Processor supports HW virtualization:\s*yes\s*$') {
        Write-Host 'VBoxManage hostinfo reports hardware virtualization support; an actual headless VM start preflight will verify it.'
    }
    else {
        Write-Warning 'VBoxManage hostinfo did not report hardware virtualization capability; the actual headless VM start preflight will decide whether VM execution checks can run.'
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

    if ([string]::IsNullOrWhiteSpace($vmExecutionSkipReason)) {
        Write-Host 'Preflighting actual headless VM execution before enabling launch/save-state integration assertions.'
        $preflightOutput = (& $vboxManage startvm $machineName --type headless 2>&1 | Out-String)
        $preflightExitCode = $LASTEXITCODE
        if ($preflightExitCode -eq 0) {
            Start-Sleep -Seconds 3
            $powerOffOutput = (& $vboxManage controlvm $machineName poweroff 2>&1 | Out-String)
            if ($LASTEXITCODE -ne 0) {
                throw "VM execution preflight started the VM but could not power it off cleanly: $powerOffOutput"
            }
            Write-Host 'PASS: VBoxManage started and powered off the disposable VM; VM execution checks will run.'
        }
        elseif ($preflightOutput -match '(?i)VERR_VMX_NO_VMX|VERR_SVM_NO_SVM|VERR_NEM_NOT_AVAILABLE|VERR_NEM_NOT_ENABLED|VERR_SUPDRV_COMPONENT_NOT_FOUND|VERR_VMM_DRIVER_NOT_INSTALLED') {
            $vmExecutionSkipReason = "VBoxManage headless preflight confirmed unavailable host/nested virtualization: $preflightOutput"
            Write-Warning "Skipping only VM execution checks: $vmExecutionSkipReason"
        }
        elseif ($preflightOutput -match '(?i)VERR_NEM_VM_CREATE_FAILED') {
            $vmLogPath = Join-Path $machineFolder 'Logs\VBox.log'
            $vmLogContent = if (Test-Path -LiteralPath $vmLogPath) {
                Get-Content -LiteralPath $vmLogPath -Raw -ErrorAction Stop
            }
            else {
                ''
            }

            if ($vmLogContent -match '(?im)^\s*.*CPUM:\s*No hardware-virtualization capability detected\s*$') {
                $vmExecutionSkipReason = "VBoxManage reported VERR_NEM_VM_CREATE_FAILED and VBox.log explicitly reported no hardware-virtualization capability ($vmLogPath)."
                Write-Warning "Skipping only VM execution checks: $vmExecutionSkipReason"
            }
            else {
                $vmLogTail = if ([string]::IsNullOrWhiteSpace($vmLogContent)) {
                    'VBox.log was not available.'
                }
                else {
                    ($vmLogContent -split '\r?\n' | Select-Object -Last 30) -join [Environment]::NewLine
                }
                throw ("VBoxManage headless VM execution preflight failed with VERR_NEM_VM_CREATE_FAILED, but VBox.log did not confirm unavailable hardware virtualization. This remains a test failure: $preflightOutput" + [Environment]::NewLine + "VM log: $vmLogPath" + [Environment]::NewLine + $vmLogTail)
            }
        }
        else {
            throw "VBoxManage headless VM execution preflight failed for an unclassified reason; this remains a test failure: $preflightOutput"
        }
    }

    $env:VBOX_RUN_REAL_COM_INTEGRATION = '1'
    $env:VBOX_INTEGRATION_MACHINE_NAME = $machineName
    $env:VBOX_INTEGRATION_API_VERSION = $version
    $env:VBOX_INTEGRATION_LOG_FOLDER = Join-Path $machineFolder 'Logs'
    $env:VBOX_SKIP_VM_EXECUTION_REASON = $vmExecutionSkipReason

    Write-Host 'Running the real COM runtime integration test.'
    & dotnet test $testProject --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~VirtualBoxRuntimeIntegrationTests|FullyQualifiedName~VirtualBoxMachine' --results-directory $artifactRoot --logger 'trx;LogFileName=virtualbox-runtime-integration.trx'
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

        $systemProperties = Get-VBoxSystemPropertiesInfo -Connection $moduleConnection
        if ($systemProperties.MaxGuestVRAM -lt $systemProperties.MinGuestVRAM -or
            $systemProperties.InfoVDSize -le 0) {
            throw "Get-VBoxSystemPropertiesInfo returned invalid guest video-memory or virtual-disk limits: minVRAM=$($systemProperties.MinGuestVRAM), maxVRAM=$($systemProperties.MaxGuestVRAM), InfoVDSize=$($systemProperties.InfoVDSize)."
        }
        Write-Host "PASS: ISystemProperties MinGuestVRAM=$($systemProperties.MinGuestVRAM) MB, MaxGuestVRAM=$($systemProperties.MaxGuestVRAM) MB, InfoVDSize=$($systemProperties.InfoVDSize)."
        Write-Host "PASS: ISystemProperties disk thresholds warning=$($systemProperties.FreeDiskSpaceWarning)/$($systemProperties.FreeDiskSpacePercentWarning)% error=$($systemProperties.FreeDiskSpaceError)/$($systemProperties.FreeDiskSpacePercentError)% and log history=$($systemProperties.LogHistoryCount)."
        Write-Host "PASS: ISystemProperties defaults logging=$($systemProperties.LoggingLevel), VRDE auth=$($systemProperties.VRDEAuthLibrary), web-service auth=$($systemProperties.WebServiceAuthLibrary), VRDE pack=$($systemProperties.DefaultVRDEExtPack), autostart=$($systemProperties.AutostartDatabasePath), additions ISO=$($systemProperties.DefaultAdditionsISO), frontend=$($systemProperties.DefaultFrontend), proxy URL=$($systemProperties.ProxyURL)."

        # Create a medium definition without allocating backing storage. This exercises
        # IVirtualBox.CreateMedium through the selected release's generated COM ABI.
        $createdMedium = $null
        $createdMediumPath = Join-Path $env:TEMP ('VirtualBox.PowerShell.CreateMedium.' + [Guid]::NewGuid().ToString('N') + '.vdi')
        try {
            $createdMedium = New-VBoxMedium -Format 'VDI' -Location $createdMediumPath `
                -AccessMode ReadWrite -DeviceType HardDisk -Connection $moduleConnection -Confirm:$false
            if ([string]::IsNullOrWhiteSpace($createdMedium.Id) -or
                $createdMedium.Location -ne $createdMediumPath -or
                $createdMedium.DeviceType -ne [VirtualBox.Runtime.VirtualBoxDeviceType]::HardDisk) {
                throw 'CreateMedium returned metadata that does not match the requested medium definition.'
            }
            $createStorageProgress = $null
            try {
                $createStorageProgress = $createdMedium.CreateBaseStorage([long](16MB), @('Standard'))
                $createStorageProgress.WaitForCompletion(-1)
            }
            finally {
                if ($null -ne $createStorageProgress) { $createStorageProgress.Dispose() }
            }
            if (-not (Test-Path -LiteralPath $createdMediumPath -PathType Leaf)) {
                throw 'CreateBaseStorage completed but did not create the requested backing file.'
            }

            $foundMedium = Get-VBoxRegisteredMedium -Id $createdMedium.Id -Connection $moduleConnection
            try {
                if ($null -eq $foundMedium -or $foundMedium.Location -ne $createdMediumPath) {
                    throw 'FindMedium did not return the registered medium by UUID after CreateBaseStorage.'
                }
            }
            finally {
                if ($null -ne $foundMedium) { $foundMedium.Dispose() }
            }

            $registeredHardDisks = Get-VBoxRegisteredMedium -DeviceType HardDisk -Connection $moduleConnection
            try {
                $registeredMatch = @($registeredHardDisks | Where-Object { $_.Id -eq $createdMedium.Id })
                if ($registeredMatch.Count -ne 1) {
                    $observedIds = @($registeredHardDisks | ForEach-Object { $_.Id }) -join ', '
                    throw "GetMedia(HardDisk) returned $($registeredHardDisks.Count) media; expected the new UUID $($createdMedium.Id). Observed IDs: $observedIds"
                }
            }
            finally {
                foreach ($registeredMedium in $registeredHardDisks) { $registeredMedium.Dispose() }
            }
            Write-Host 'PASS: GetMedia enumerated registered media and FindMedium resolved the UUID without closing the registered medium.'

            $resizeProgress = $null
            try {
                $resizeProgress = $createdMedium.Resize([long](32MB))
                $resizeProgress.WaitForCompletion(-1)
            }
            finally {
                if ($null -ne $resizeProgress) { $resizeProgress.Dispose() }
            }
            # Refresh the IMedium state before reading metadata again; VirtualBox may
            # retain the pre-operation medium information on the existing COM object.
            $null = $createdMedium.RefreshState()
            $resizedLogicalSize = $createdMedium.LogicalSize
            if ($resizedLogicalSize -ne [long](32MB)) {
                throw "Resize completed but the refreshed medium logical size was $resizedLogicalSize bytes, not 33554432 bytes."
            }

            $deleteStorageProgress = $null
            try {
                $deleteStorageProgress = $createdMedium.DeleteStorage()
                $deleteStorageProgress.WaitForCompletion(-1)
            }
            finally {
                if ($null -ne $deleteStorageProgress) { $deleteStorageProgress.Dispose() }
            }
            if (Test-Path -LiteralPath $createdMediumPath) {
                throw 'DeleteStorage completed but the backing file still exists.'
            }
            Write-Host 'PASS: New-VBoxMedium, CreateBaseStorage, Resize and DeleteStorage completed on the installed VirtualBox runtime.'
        }
        finally {
            if ($null -ne $createdMedium) { $createdMedium.Dispose() }
        }

        # Exercise a destructive merge using only disposable media created by this test.
        # The child is created as a differencing image of the base, then merged back.
        $mergeBaseMedium = $null
        $mergeChildMedium = $null
        $mergeBasePath = Join-Path $env:TEMP ('VirtualBox.PowerShell.MergeBase.' + [Guid]::NewGuid().ToString('N') + '.vdi')
        $mergeChildPath = Join-Path $env:TEMP ('VirtualBox.PowerShell.MergeChild.' + [Guid]::NewGuid().ToString('N') + '.vdi')
        $mergeBaseProgress = $null
        $mergeDiffProgress = $null
        $mergeProgress = $null
        try {
            $mergeBaseMedium = New-VBoxMedium -Format 'VDI' -Location $mergeBasePath `
                -AccessMode ReadWrite -DeviceType HardDisk -Connection $moduleConnection -Confirm:$false
            $mergeBaseProgress = $mergeBaseMedium.CreateBaseStorage([long](16MB), @('Standard'))
            $mergeBaseProgress.WaitForCompletion(-1)
            $mergeBaseProgress.Dispose()
            $mergeBaseProgress = $null

            $mergeChildMedium = New-VBoxMedium -Format 'VDI' -Location $mergeChildPath `
                -AccessMode ReadWrite -DeviceType HardDisk -Connection $moduleConnection -Confirm:$false
            $mergeDiffProgress = $mergeBaseMedium.CreateDiffStorage($mergeChildMedium, @('Standard'))
            $mergeDiffProgress.WaitForCompletion(-1)
            $mergeDiffProgress.Dispose()
            $mergeDiffProgress = $null

            if (-not (Test-Path -LiteralPath $mergeBasePath -PathType Leaf) -or
                -not (Test-Path -LiteralPath $mergeChildPath -PathType Leaf)) {
                throw 'CreateDiffStorage did not create both disposable VDI backing files.'
            }

            $mergeSourceState = $mergeBaseMedium.RefreshState()
            $mergeTargetState = $mergeChildMedium.RefreshState()
            Write-Host "Merge preconditions: source-state=$mergeSourceState; target-state=$mergeTargetState"
            if ($mergeSourceState -in @([VirtualBox.Runtime.VirtualBoxMediumState]::LockedRead, [VirtualBox.Runtime.VirtualBoxMediumState]::LockedWrite) -or
                $mergeTargetState -in @([VirtualBox.Runtime.VirtualBoxMediumState]::LockedRead, [VirtualBox.Runtime.VirtualBoxMediumState]::LockedWrite)) {
                throw "MergeTo precondition failed: source or target medium is locked (source=$mergeSourceState; target=$mergeTargetState)."
            }

            if (-not $mergeBaseMedium.SupportsMergeTo) {
                if ($mergeBaseMedium.IsDisposed -or $mergeChildMedium.IsDisposed) {
                    throw 'The 6.1 MergeTo guard unexpectedly invalidated one of the medium wrappers.'
                }
                $baseBackingExists = Test-Path -LiteralPath $mergeBasePath -PathType Leaf
                $childBackingExists = Test-Path -LiteralPath $mergeChildPath -PathType Leaf
                if (-not $baseBackingExists -or -not $childBackingExists) {
                    throw 'The 6.1 MergeTo guard unexpectedly changed the disposable medium backing files.'
                }
                $null = $mergeBaseMedium.RefreshState()
                $null = $mergeChildMedium.RefreshState()
                Write-Host 'PASS: MergeTo is safely disabled for the 6.1 profile; both disposable media remain accessible and no COM merge was attempted.'
            }
            else {
                Write-Host "Merge wrapper types: source=$($mergeBaseMedium.GetType().FullName); target=$($mergeChildMedium.GetType().FullName)"
                try {
                    $mergeProgress = $mergeBaseMedium.MergeTo($mergeChildMedium)
                    Write-Host "Merge progress type: $($mergeProgress.GetType().FullName)"
                    $mergeProgress.WaitForCompletion(120000)
                    $mergeProgress.Dispose()
                    $mergeProgress = $null
                }
                catch {
                    $mergeProgress = $null
                    Write-Host "MergeTo failed: $($_.Exception.ToString())"
                    $serviceLogDirectory = Join-Path $env:USERPROFILE '.VirtualBox'
                    if (Test-Path -LiteralPath $serviceLogDirectory -PathType Container) {
                        Get-ChildItem -LiteralPath $serviceLogDirectory -Filter 'VBoxSVC.log*' -File -ErrorAction SilentlyContinue |
                            Sort-Object LastWriteTime -Descending |
                            Select-Object -First 2 |
                            ForEach-Object {
                                Write-Host "--- VBoxSVC diagnostic: $($_.FullName) ---"
                                Get-Content -LiteralPath $_.FullName -Tail 120
                            }
                    }
                    throw
                }

                $sourceInvalidated = $mergeBaseMedium.IsDisposed
                Write-Host "Merge source wrapper disposed: $sourceInvalidated"
                $baseBackingExists = Test-Path -LiteralPath $mergeBasePath -PathType Leaf
                $childBackingExists = Test-Path -LiteralPath $mergeChildPath -PathType Leaf
                Write-Host "Merge backing files after completion: source-base=$baseBackingExists; target-child=$childBackingExists"
                if (-not $sourceInvalidated) {
                    throw 'MergeTo completed but the source base-medium wrapper was not invalidated.'
                }
                if ($baseBackingExists) {
                    throw 'MergeTo completed but the source base-medium backing file still exists.'
                }
                if (-not $childBackingExists) {
                    throw 'MergeTo completed but the target differencing medium backing file is missing.'
                }
                $targetMediumId = $mergeChildMedium.Id
                if ([string]::IsNullOrWhiteSpace($targetMediumId)) {
                    throw 'MergeTo completed but the target medium no longer exposes its identifier.'
                }
                $null = $mergeChildMedium.RefreshState()
                Write-Host 'PASS: CreateDiffStorage and forward MergeTo completed; the source wrapper was invalidated and the target child became the resulting base medium.'
            }
        }
        finally {
            foreach ($pendingProgress in @($mergeProgress, $mergeDiffProgress, $mergeBaseProgress)) {
                if ($null -ne $pendingProgress) {
                    try { $pendingProgress.Dispose() } catch { Write-Warning "Could not dispose merge test progress: $($_.Exception.Message)" }
                }
            }
            if ($null -ne $mergeChildMedium -and (Test-Path -LiteralPath $mergeChildPath)) {
                try {
                    $cleanupChildProgress = $mergeChildMedium.DeleteStorage()
                    try { $cleanupChildProgress.WaitForCompletion(-1) } finally { $cleanupChildProgress.Dispose() }
                }
                catch { Write-Warning "Could not remove disposable merge child medium: $($_.Exception.Message)" }
            }
            if ($null -ne $mergeBaseMedium -and (Test-Path -LiteralPath $mergeBasePath)) {
                try {
                    $cleanupBaseProgress = $mergeBaseMedium.DeleteStorage()
                    try { $cleanupBaseProgress.WaitForCompletion(-1) } finally { $cleanupBaseProgress.Dispose() }
                }
                catch { Write-Warning "Could not remove disposable merge base medium: $($_.Exception.Message)" }
            }
            if ($null -ne $mergeChildMedium) { $mergeChildMedium.Dispose() }
            if ($null -ne $mergeBaseMedium) { $mergeBaseMedium.Dispose() }
        }

        # Exercise the release-aware generic interface bridge against the live COM server.
        # Each result owns an independent COM reference and must be disposed explicitly.
        foreach ($interfaceCase in @(
            @{ InterfaceName = 'IVirtualBox'; ObjectKind = 'Root' },
            @{ InterfaceName = 'IHost'; ObjectKind = 'Host' },
            @{ InterfaceName = 'ISystemProperties'; ObjectKind = 'SystemProperties' }
        )) {
            $interfaceLease = $null
            try {
                $interfaceLease = Get-VBoxComInterface -InputObject $moduleConnection `
                    -ObjectKind $interfaceCase.ObjectKind -InterfaceName $interfaceCase.InterfaceName
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($interfaceLease.Value)) {
                    throw "Get-VBoxComInterface returned a non-COM value for $($interfaceCase.InterfaceName)."
                }
                Write-Host "PASS: Get-VBoxComInterface queried $($interfaceCase.InterfaceName) ($($interfaceCase.ObjectKind))."
            }
            finally {
                if ($null -ne $interfaceLease) { $interfaceLease.Dispose() }
            }
        }

        $moduleMachine = $null
        $machineInterfaceLease = $null
        try {
            $moduleMachine = Get-VBoxMachine -Name $machineName -Connection $moduleConnection
            $machineInterfaceLease = Get-VBoxComInterface -InputObject $moduleMachine `
                -InterfaceName 'IMachine' -Connection $moduleConnection
            if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($machineInterfaceLease.Value)) {
                throw 'Get-VBoxComInterface returned a non-COM value for IMachine.'
            }
            Write-Host 'PASS: Get-VBoxComInterface queried IMachine from a managed machine handle.'

            $networkAdapterSnapshot = Get-VBoxNetworkAdapter -Machine $moduleMachine -Slot ([uint32]0)
            if ($null -eq $networkAdapterSnapshot -or $networkAdapterSnapshot.Slot -ne [uint32]0) {
                throw 'Get-VBoxNetworkAdapter did not return the requested slot snapshot.'
            }
            Write-Host 'PASS: Get-VBoxNetworkAdapter returned a release-neutral network adapter configuration snapshot.'

            $releaseProfile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($moduleConnection.Version)
            $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
                Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
                Select-Object -First 1
            if ($null -eq $interopAssembly) { throw 'VirtualBox.Interop assembly is not loaded.' }
            $machineInterfaceType = $interopAssembly.GetType(($releaseProfile.InteropNamespace + '.IMachine'), $false, $false)
            if ($null -eq $machineInterfaceType) { throw 'Could not resolve the release-specific IMachine interface.' }

            $convertedMachineLease = $null
            try {
                $ownedMachinePointer = [VirtualBox.Runtime.ComObjectMarshaller]::GetInterfacePointer(
                    $machineInterfaceLease.Value, $machineInterfaceType)
                $convertedMachineLease = ConvertTo-VBoxComInterface -Pointer $ownedMachinePointer `
                    -InterfaceName 'IMachine' -Connection $moduleConnection
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($convertedMachineLease.Value)) {
                    throw 'ConvertTo-VBoxComInterface returned a non-COM value for IMachine.'
                }
                Write-Host 'PASS: ConvertTo-VBoxComInterface converted an owned IMachine interface pointer.'
            }
            finally {
                if ($null -ne $convertedMachineLease) { $convertedMachineLease.Dispose() }
            }

            $networkAdapterLease = $null
            try {
                $networkAdapterLease = Get-VBoxNetworkAdapterInterface -Machine $moduleMachine `
                    -Slot ([uint32]0) -Connection $moduleConnection
                Write-Host 'PASS: Get-VBoxNetworkAdapterInterface returned from the strongly typed IMachine.GetNetworkAdapter call.'
                if ($null -eq $networkAdapterLease -or
                    -not [System.Runtime.InteropServices.Marshal]::IsComObject($networkAdapterLease.Value)) {
                    throw 'Get-VBoxNetworkAdapterInterface did not return a typed COM lease.'
                }
                Write-Host 'PASS: Get-VBoxNetworkAdapterInterface returned a typed child INetworkAdapter COM lease.'
            }
            finally {
                if ($null -ne $networkAdapterLease) { $networkAdapterLease.Dispose() }
            }

            $storageControllerLeaseByName = $null
            $storageControllerLeaseByInstance = $null
            try {
                $storageControllerSnapshot = @(Get-VBoxStorageController -Machine $moduleMachine | Select-Object -First 1)
                if ($storageControllerSnapshot.Count -eq 0) {
                    throw 'The integration machine has no storage controller to query.'
                }
                $storageControllerSnapshot = $storageControllerSnapshot[0]
                $storageControllerLeaseByName = Get-VBoxStorageControllerInterface -Machine $moduleMachine `
                    -Name $storageControllerSnapshot.Name -Connection $moduleConnection
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($storageControllerLeaseByName.Value)) {
                    throw 'Get-VBoxStorageControllerInterface -Name returned a non-COM value.'
                }
                Write-Host 'PASS: Get-VBoxStorageControllerInterface resolved IStorageController by name.'

                $storageBus = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxStorageBus], [string]$storageControllerSnapshot.Bus, $true)
                $storageControllerLeaseByInstance = Get-VBoxStorageControllerInterface -Machine $moduleMachine `
                    -Bus $storageBus -Instance ([uint32]$storageControllerSnapshot.Instance) -Connection $moduleConnection
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($storageControllerLeaseByInstance.Value)) {
                    throw 'Get-VBoxStorageControllerInterface -Bus/-Instance returned a non-COM value.'
                }
                Write-Host 'PASS: Get-VBoxStorageControllerInterface resolved IStorageController by bus and instance.'
            }
            finally {
                if ($null -ne $storageControllerLeaseByInstance) { $storageControllerLeaseByInstance.Dispose() }
                if ($null -ne $storageControllerLeaseByName) { $storageControllerLeaseByName.Dispose() }
            }

            $usbControllerName = 'SDK USB Controller ' + [Guid]::NewGuid().ToString('N')
            $usbControllerLease = $null
            $usbControllerAdded = $false
            try {
                $usbControllerLease = Add-VBoxMachineUsbController -Machine $moduleMachine `
                    -Name $usbControllerName -Type ([VirtualBox.Runtime.VirtualBoxUsbControllerType]::XHCI) `
                    -Connection $moduleConnection -Confirm:$false
                $usbControllerAdded = $true
                if ((Get-VBoxMachineUsbControllerCount -Machine $moduleMachine -Type ([VirtualBox.Runtime.VirtualBoxUsbControllerType]::XHCI)) -ne 1) {
                    throw 'Get-VBoxMachineUsbControllerCount did not report the newly added XHCI controller.'
                }
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($usbControllerLease.Value)) {
                    throw 'Add-VBoxMachineUsbController did not return an IUSBController COM lease.'
                }
                $usbControllerLease.Dispose()
                $usbControllerLease = $null

                $usbControllerSnapshot = @(Get-VBoxMachineUsbController -Machine $moduleMachine |
                    Where-Object { $_.Name -eq $usbControllerName })
                if ($usbControllerSnapshot.Count -ne 1 -or $usbControllerSnapshot[0].Type -ne 'XHCI') {
                    throw 'Get-VBoxMachineUsbController did not return the added XHCI controller snapshot.'
                }

                $usbControllerLease = Get-VBoxMachineUsbControllerInterface -Machine $moduleMachine `
                    -Name $usbControllerName -Connection $moduleConnection
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($usbControllerLease.Value)) {
                    throw 'Get-VBoxMachineUsbControllerInterface did not return an IUSBController COM lease.'
                }
                $usbControllerLease.Dispose()
                $usbControllerLease = $null

                Remove-VBoxMachineUsbController -Machine $moduleMachine -Name $usbControllerName -Confirm:$false
                $usbControllerAdded = $false
                if (@(Get-VBoxMachineUsbController -Machine $moduleMachine | Where-Object { $_.Name -eq $usbControllerName }).Count -ne 0) {
                    throw 'Remove-VBoxMachineUsbController did not remove the named controller.'
                }
                if ((Get-VBoxMachineUsbControllerCount -Machine $moduleMachine -Type ([VirtualBox.Runtime.VirtualBoxUsbControllerType]::XHCI)) -ne 0) {
                    throw 'Get-VBoxMachineUsbControllerCount did not report zero XHCI controllers after removal.'
                }
                Write-Host 'PASS: USB controller add, snapshot, typed COM lookup and removal completed.'
            }
            finally {
                if ($null -ne $usbControllerLease) { $usbControllerLease.Dispose() }
                if ($usbControllerAdded) {
                    Remove-VBoxMachineUsbController -Machine $moduleMachine -Name $usbControllerName -Confirm:$false
                }
            }

            $moduleMedium = $null
            $mediumInterfaceLease = $null
            try {
                $mediumAttachment = @($moduleMachine.GetMediumAttachments()) | Select-Object -First 1
                if ($null -eq $mediumAttachment) {
                    throw 'The integration machine has no attached medium to query.'
                }
                $moduleMedium = Get-VBoxMedium -Machine $moduleMachine `
                    -ControllerName $mediumAttachment.Controller -ControllerPort $mediumAttachment.Port `
                    -Device $mediumAttachment.Device
                $mediumInterfaceLease = Get-VBoxComInterface -InputObject $moduleMedium `
                    -InterfaceName 'IMedium' -Connection $moduleConnection
                if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($mediumInterfaceLease.Value)) {
                    throw 'Get-VBoxComInterface returned a non-COM value for IMedium.'
                }
                Write-Host 'PASS: Get-VBoxComInterface queried IMedium from an opened medium handle.'
            }
            finally {
                if ($null -ne $mediumInterfaceLease) { $mediumInterfaceLease.Dispose() }
                if ($null -ne $moduleMedium) { $moduleMedium.Dispose() }
            }

            $snapshotOperation = $null
            $snapshotProgressLease = $null
            try {
                $snapshotName = 'ComInterfaceProbe-' + [Guid]::NewGuid().ToString('N')
                $snapshotOperation = New-VBoxSnapshot -Machine $moduleMachine -Name $snapshotName `
                    -Description 'Temporary COM interface integration probe' -Confirm:$false
                try {
                    $snapshotProgressLease = Get-VBoxComInterface -InputObject $snapshotOperation.Progress `
                        -InterfaceName 'IProgress' -Connection $moduleConnection
                    if (-not [System.Runtime.InteropServices.Marshal]::IsComObject($snapshotProgressLease.Value)) {
                        throw 'Get-VBoxComInterface returned a non-COM value for IProgress.'
                    }
                    Write-Host 'PASS: Get-VBoxComInterface queried IProgress from a snapshot operation.'
                }
                finally {
                    if ($null -ne $snapshotProgressLease) { $snapshotProgressLease.Dispose() }
                }
            }
            finally {
                if ($null -ne $snapshotOperation) {
                    $snapshotResult = Wait-VBoxOperation -Operation $snapshotOperation -TimeoutMilliseconds 120000
                    if (-not [string]::IsNullOrWhiteSpace($snapshotResult.SnapshotId)) {
                        $deleteOperation = Remove-VBoxSnapshot -Machine $moduleMachine `
                            -SnapshotId $snapshotResult.SnapshotId -Confirm:$false
                        Wait-VBoxOperation -Operation $deleteOperation -TimeoutMilliseconds 120000 | Out-Null
                    }
                }
            }
        }
        finally {
            if ($null -ne $machineInterfaceLease) { $machineInterfaceLease.Dispose() }
            if ($null -ne $moduleMachine) { $moduleMachine.Dispose() }
        }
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
    $env:VBOX_RUN_ENCRYPTION_INTEGRATION = $previousEncryptionRunFlag
    $env:VBOX_INTEGRATION_MACHINE_NAME = $previousMachineName
    $env:VBOX_INTEGRATION_API_VERSION = $previousApiVersion
    $env:VBOX_INTEGRATION_LOG_FOLDER = $previousLogFolder
    $env:VBOX_SKIP_VM_EXECUTION_REASON = $previousVmExecutionSkipReason
}
