[CmdletBinding()]
param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$moduleRoot = Join-Path $repositoryRoot 'module/VirtualBox.PowerShell'
$manifestPath = Join-Path $moduleRoot 'VirtualBox.PowerShell.psd1'
$moduleScript = Join-Path $moduleRoot 'VirtualBox.PowerShell.psm1'

if (-not $SkipBuild) { & (Join-Path $PSScriptRoot 'Build-PowerShellModule.ps1') }

foreach ($path in @($manifestPath, $moduleScript)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required module file is missing: $path" }
}
$tokens = $null
$parseErrors = $null
[System.Management.Automation.Language.Parser]::ParseFile($moduleScript, [ref]$tokens, [ref]$parseErrors) | Out-Null
if ($parseErrors.Count -gt 0) {
    $parseErrors | ForEach-Object { Write-Error $_.Message }
    throw 'PowerShell module script contains parser errors.'
}

$module = Import-Module $manifestPath -Force -PassThru -ErrorAction Stop
$expectedCommands = @(
    'Connect-VirtualBox',
    'Disconnect-VirtualBox',
    'Get-VBoxVersion',
    'Get-VBoxComInterface',
    'Get-VBoxNetworkAdapter',
    'Get-VBoxNetworkAdapterInterface',
    'Get-VBoxMachine',
    'New-VBoxMachine',
    'Register-VBoxMachine',
    'Set-VBoxMachine',
    'Remove-VBoxMachine',
    'Get-VBoxStorageController',
    'Get-VBoxStorageControllerInterface',
    'Add-VBoxStorageController',
    'Remove-VBoxStorageController',
    'Set-VBoxStorageControllerPortCount',
    'Set-VBoxStorageControllerType',
    'Set-VBoxStorageControllerUseHostIOCache',
    'Set-VBoxStorageControllerBootable',
    'Get-VBoxMediumAttachment',
    'Open-VBoxMedium',
    'New-VBoxMedium',
    'Get-VBoxMedium',
    'Get-VBoxRegisteredMedium',
    'ConvertTo-VBoxComInterface',
    'Close-VBoxMedium',
    'Add-VBoxMediumAttachment',
    'Remove-VBoxMediumAttachment',
    'Get-VBoxMachineSummary',
    'Get-VBoxMachineAcpiStatus',
    'Get-VBoxMachineConfiguration',
    'Get-VBoxMachineExtraData',
    'Set-VBoxMachineExtraData',
    'Get-VBoxMachineGroups',
    'Get-VBoxCurrentSnapshot',
    'Get-VBoxSnapshot',
    'Restore-VBoxSnapshot',
    'Get-VBoxHostUsbDevice',
    'Get-VBoxHostNetworkInterface',
    'Get-VBoxMachineGuestProperty',
    'Get-VBoxMachineSharedFolder',
    'Add-VBoxMachineSharedFolder',
    'Remove-VBoxMachineSharedFolder',
    'Get-VBoxMachineUsbController',
    'Add-VBoxMachineUsbController',
    'Get-VBoxMachineUsbControllerInterface',
    'Get-VBoxMachineUsbControllerCount',
    'Remove-VBoxMachineUsbController',
    'Get-VBoxMachineNetworkAdapter',
    'Set-VBoxMachineNetworkAdapter',
    'Get-VBoxMachineNetworkAdapterProperty',
    'Set-VBoxMachineNetworkAdapterProperty',
    'Get-VBoxMachineNetworkAdapterNatEngine',
    'Set-VBoxMachineNetworkAdapterNatEngine',
    'Add-VBoxMachineNetworkAdapterNatRedirect',
    'Remove-VBoxMachineNetworkAdapterNatRedirect',
    'Get-VBoxMachineUsbDeviceFilter',
    'Add-VBoxMachineUsbDeviceFilter',
    'Set-VBoxMachineUsbDeviceFilter',
    'Remove-VBoxMachineUsbDeviceFilter',
    'Get-VBoxHostUsbDeviceFilter',
    'Add-VBoxHostUsbDeviceFilter',
    'Remove-VBoxHostUsbDeviceFilter',
    'Get-VBoxMachineGuestProperties',
    'Set-VBoxMachineGuestProperty',
    'Remove-VBoxMachineGuestProperty',
    'Get-VBoxHost',
    'Get-VBoxSystemProperties',
    'Get-VBoxHostInfo',
    'Get-VBoxSystemPropertiesInfo',
    'Start-VBoxMachine',
    'Stop-VBoxMachine',
    'Suspend-VBoxMachine',
    'Resume-VBoxMachine',
    'Reset-VBoxMachine',
    'Send-VBoxPowerButton',
    'Send-VBoxSleepButton',
    'Save-VBoxMachineState',
    'New-VBoxSnapshot',
    'Remove-VBoxSnapshot',
    'Wait-VBoxOperation',
    'New-VBoxMediumStorage',
    'New-VBoxDifferencingMediumStorage',
    'Copy-VBoxMedium',
    'Copy-VBoxMediumBase',
    'Resize-VBoxMediumClone',
    'Lock-VBoxMediumRead',
    'Lock-VBoxMediumWrite',
    'Unlock-VBoxMedium',
    'Remove-VBoxMediumStorage',
    'Resize-VBoxMedium',
    'Compact-VBoxMedium',
    'Move-VBoxMedium'
)
foreach ($commandName in @('Add-VBoxHostUsbDeviceFilter','Set-VBoxHostUsbDeviceFilter','Remove-VBoxHostUsbDeviceFilter','Add-VBoxMachineUsbDeviceFilter','Set-VBoxMachineUsbDeviceFilter','Remove-VBoxMachineUsbDeviceFilter')) {
    $command = Get-Command $commandName -Module $module.Name
    if (-not $command.Parameters.ContainsKey('WhatIf') -or -not $command.Parameters.ContainsKey('Confirm')) {
        throw "$commandName must support WhatIf and Confirm through ShouldProcess."
    }
    $binding = @($command.ScriptBlock.Attributes | Where-Object { $_ -is [System.Management.Automation.CmdletBindingAttribute] }) | Select-Object -First 1
    if ($null -eq $binding -or -not $binding.SupportsShouldProcess) {
        throw "$commandName must declare SupportsShouldProcess."
    }
}
$addHostUsbFilterCommand = Get-Command Add-VBoxHostUsbDeviceFilter -Module $module.Name
if (-not $addHostUsbFilterCommand.Parameters.ContainsKey('Action')) {
    throw 'Add-VBoxHostUsbDeviceFilter must expose the host filter Action parameter.'
}
if ($null -ne (Add-VBoxMachineUsbDeviceFilter -Name 'WhatIf machine filter' -Position 0 -WhatIf)) {
    throw 'Add-VBoxMachineUsbDeviceFilter -WhatIf must not mutate a machine or return data.'
}
if ($null -ne (Set-VBoxMachineUsbDeviceFilter -Position 0 -Name 'WhatIf machine filter' -WhatIf)) {
    throw 'Set-VBoxMachineUsbDeviceFilter -WhatIf must not mutate a machine or return data.'
}
if ($null -ne (Remove-VBoxMachineUsbDeviceFilter -Position 0 -WhatIf)) {
    throw 'Remove-VBoxMachineUsbDeviceFilter -WhatIf must not mutate a machine or return data.'
}

if ($null -ne (Add-VBoxHostUsbDeviceFilter -Name 'WhatIf filter' -Position 0 -WhatIf)) {
    throw 'Add-VBoxHostUsbDeviceFilter -WhatIf must not create a filter or return data.'
}
if ($null -ne (Set-VBoxHostUsbDeviceFilter -Position 0 -Name 'WhatIf filter' -WhatIf)) {
    throw 'Set-VBoxHostUsbDeviceFilter -WhatIf must not update a filter or return data.'
}
if ($null -ne (Remove-VBoxHostUsbDeviceFilter -Position 0 -WhatIf)) {
    throw 'Remove-VBoxHostUsbDeviceFilter -WhatIf must not remove a filter or return data.'
}

$usbFilterActionProperty = [VirtualBox.Runtime.VirtualBoxUsbDeviceFilter].GetProperty('Action')
if ($null -eq $usbFilterActionProperty) {
    throw 'VirtualBoxUsbDeviceFilter must expose the host-only Action snapshot property.'
}

$actualCommands = @(Get-Command -Module $module.Name -CommandType Function | Select-Object -ExpandProperty Name)
$missing = @($expectedCommands | Where-Object { $_ -notin $actualCommands })
if ($missing.Count -gt 0) { throw "Module is missing expected exported functions: $($missing -join ', ')" }
$newMediumCommand = Get-Command New-VBoxMedium -Module $module.Name
foreach ($parameterName in @('Format','Location','DeviceType','AccessMode','Connection')) {
    if (-not $newMediumCommand.Parameters.ContainsKey($parameterName)) {
        throw "New-VBoxMedium must expose the '$parameterName' parameter."
    }
}
if ($newMediumCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'New-VBoxMedium Connection parameter must be a VirtualBoxConnection.'
}
$registeredMediumCommand = Get-Command Get-VBoxRegisteredMedium -Module $module.Name
foreach ($parameterName in @('Id','DeviceType','Connection')) {
    if (-not $registeredMediumCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxRegisteredMedium must expose the '$parameterName' parameter."
    }
}
if ($registeredMediumCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Get-VBoxRegisteredMedium Connection parameter must be a VirtualBoxConnection.'
}
$formatParameterAttributes = @($newMediumCommand.Parameters['Format'].Attributes | Where-Object { $_ -is [System.Management.Automation.ParameterAttribute] })
if ($formatParameterAttributes.Count -eq 0 -or -not $formatParameterAttributes[0].Mandatory) {
    throw 'New-VBoxMedium Format parameter must be mandatory.'
}
$cmdletBindingAttribute = @($newMediumCommand.ScriptBlock.Attributes | Where-Object { $_ -is [System.Management.Automation.CmdletBindingAttribute] }) | Select-Object -First 1
if ($null -eq $cmdletBindingAttribute -or -not $cmdletBindingAttribute.SupportsShouldProcess) {
    throw 'New-VBoxMedium must support ShouldProcess for WhatIf/Confirm safety.'
}
$whatIfLocation = Join-Path ([System.IO.Path]::GetTempPath()) ('New-VBoxMedium.WhatIf.' + [Guid]::NewGuid().ToString('N') + '.vdi')
$whatIfResult = New-VBoxMedium -Format VDI -Location $whatIfLocation -WhatIf
if ($null -ne $whatIfResult) {
    throw 'New-VBoxMedium -WhatIf must not create or return a medium.'
}

foreach ($commandName in @('New-VBoxMediumStorage','New-VBoxDifferencingMediumStorage','Copy-VBoxMedium','Copy-VBoxMediumBase','Resize-VBoxMediumClone','Lock-VBoxMediumRead','Lock-VBoxMediumWrite','Remove-VBoxMediumStorage','Resize-VBoxMedium','Compact-VBoxMedium','Move-VBoxMedium')) {
    $command = Get-Command $commandName -Module $module.Name
    if (-not $command.Parameters.ContainsKey('Medium') -or $command.Parameters['Medium'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMedium]) {
        throw "$commandName must accept a VirtualBoxMedium parameter."
    }
    if (-not $command.Parameters.ContainsKey('WhatIf') -or -not $command.Parameters.ContainsKey('Confirm')) {
        throw "$commandName must support WhatIf and Confirm through ShouldProcess."
    }
}
$createStorageCommand = Get-Command New-VBoxMediumStorage -Module $module.Name
if ($createStorageCommand.Parameters['LogicalSize'].ParameterType -ne [long] -or -not $createStorageCommand.Parameters['Variants']) {
    throw 'New-VBoxMediumStorage must expose a 64-bit LogicalSize and optional Variants array.'
}
$resizeMediumCommand = Get-Command Resize-VBoxMedium -Module $module.Name
if ($resizeMediumCommand.Parameters['LogicalSize'].ParameterType -ne [long]) {
    throw 'Resize-VBoxMedium must expose a 64-bit LogicalSize parameter.'
}
$moveMediumCommand = Get-Command Move-VBoxMedium -Module $module.Name
if ($moveMediumCommand.Parameters['Location'].ParameterType -ne [string]) {
    throw 'Move-VBoxMedium must expose a string Location parameter.'
}
$newMediumStorageBinding = @((Get-Command New-VBoxMediumStorage -Module $module.Name).ScriptBlock.Attributes | Where-Object { $_ -is [System.Management.Automation.CmdletBindingAttribute] }) | Select-Object -First 1
if ($null -eq $newMediumStorageBinding -or -not $newMediumStorageBinding.SupportsShouldProcess) {
    throw 'New-VBoxMediumStorage must support ShouldProcess.'
}
$whatIfMedium = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject([VirtualBox.Runtime.VirtualBoxMedium])
$whatIfStorageResult = New-VBoxMediumStorage -Medium $whatIfMedium -LogicalSize 1MB -WhatIf
if ($null -ne $whatIfStorageResult) {
    throw 'New-VBoxMediumStorage -WhatIf must not invoke storage allocation or return a progress operation.'
}
$differencingStorageCommand = Get-Command New-VBoxDifferencingMediumStorage -Module $module.Name
if ($differencingStorageCommand.Parameters['TargetMedium'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMedium]) {
    throw 'New-VBoxDifferencingMediumStorage must expose a VirtualBoxMedium TargetMedium parameter.'
}
$whatIfDiffResult = New-VBoxDifferencingMediumStorage -Medium $whatIfMedium -TargetMedium $whatIfMedium -WhatIf
if ($null -ne $whatIfDiffResult) {
    throw 'New-VBoxDifferencingMediumStorage -WhatIf must not invoke COM or return a progress operation.'
}
$whatIfDeleteResult = Remove-VBoxMediumStorage -Medium $whatIfMedium -WhatIf
$whatIfResizeResult = Resize-VBoxMedium -Medium $whatIfMedium -LogicalSize 1MB -WhatIf
$whatIfCompactResult = Compact-VBoxMedium -Medium $whatIfMedium -WhatIf
$whatIfMoveResult = Move-VBoxMedium -Medium $whatIfMedium -Location 'C:\VBoxMedium.WhatIf.vdi' -WhatIf
if ($null -ne $whatIfDeleteResult -or $null -ne $whatIfResizeResult -or $null -ne $whatIfCompactResult -or $null -ne $whatIfMoveResult) {
    throw 'Medium storage operation -WhatIf must not invoke COM or return a progress operation.'
}
$mergeMediumCommand = Get-Command Merge-VBoxMedium -Module $module.Name
if ($null -eq $mergeMediumCommand -or -not $mergeMediumCommand.Parameters.ContainsKey('Medium') -or -not $mergeMediumCommand.Parameters.ContainsKey('Target')) {
    throw 'Merge-VBoxMedium must expose Medium and Target parameters.'
}
$mergeMediumBinding = @($mergeMediumCommand.ScriptBlock.Attributes | Where-Object { $_ -is [System.Management.Automation.CmdletBindingAttribute] }) | Select-Object -First 1
if ($null -eq $mergeMediumBinding -or -not $mergeMediumBinding.SupportsShouldProcess -or $mergeMediumBinding.ConfirmImpact -ne 'High') {
    throw 'Merge-VBoxMedium must require high-impact ShouldProcess confirmation.'
}
$copyMediumCommand = Get-Command Copy-VBoxMedium -Module $module.Name
$copyMediumBaseCommand = Get-Command Copy-VBoxMediumBase -Module $module.Name
$resizeMediumCloneCommand = Get-Command Resize-VBoxMediumClone -Module $module.Name
foreach ($cloneCommand in @($copyMediumCommand, $copyMediumBaseCommand, $resizeMediumCloneCommand)) {
    if ($cloneCommand.Parameters['Target'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMedium]) {
        throw "$($cloneCommand.Name) must expose a VirtualBoxMedium Target parameter."
    }
}
if ($copyMediumCommand.Parameters['Parent'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMedium] -or
    $resizeMediumCloneCommand.Parameters['Parent'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMedium]) {
    throw 'Copy-VBoxMedium and Resize-VBoxMediumClone must expose an optional VirtualBoxMedium Parent parameter.'
}
if ($resizeMediumCloneCommand.Parameters['LogicalSize'].ParameterType -ne [long]) {
    throw 'Resize-VBoxMediumClone must expose a 64-bit LogicalSize parameter.'
}
$unlockMediumCommand = Get-Command Unlock-VBoxMedium -Module $module.Name
if ($unlockMediumCommand.Parameters['Lock'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMediumLock]) {
    throw 'Unlock-VBoxMedium must expose a VirtualBoxMediumLock parameter.'
}
$unlockBindingAttribute = @($unlockMediumCommand.ScriptBlock.Attributes | Where-Object { $_ -is [System.Management.Automation.CmdletBindingAttribute] }) | Select-Object -First 1
if ($null -eq $unlockBindingAttribute -or -not $unlockBindingAttribute.SupportsShouldProcess) {
    throw 'Unlock-VBoxMedium must support WhatIf/Confirm through ShouldProcess.'
}
$whatIfCopy = Copy-VBoxMedium -Medium $whatIfMedium -Target $whatIfMedium -WhatIf
$whatIfCopyBase = Copy-VBoxMediumBase -Medium $whatIfMedium -Target $whatIfMedium -WhatIf
$whatIfResizeClone = Resize-VBoxMediumClone -Medium $whatIfMedium -Target $whatIfMedium -LogicalSize 16777216 -WhatIf
$whatIfReadLock = Lock-VBoxMediumRead -Medium $whatIfMedium -WhatIf
$whatIfWriteLock = Lock-VBoxMediumWrite -Medium $whatIfMedium -WhatIf
$whatIfLock = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject([VirtualBox.Runtime.VirtualBoxMediumLock])
$whatIfUnlock = Unlock-VBoxMedium -Lock $whatIfLock -WhatIf
if ($null -ne $whatIfCopy -or $null -ne $whatIfCopyBase -or $null -ne $whatIfResizeClone) {
    throw 'Medium clone commands -WhatIf must not invoke COM or return progress operations.'
}
if ($null -ne $whatIfReadLock -or $null -ne $whatIfWriteLock -or $null -ne $whatIfUnlock) {
    throw 'Medium lock commands -WhatIf must not acquire, abandon or return a lock token.'
}

$networkAdapterSnapshotCommand = Get-Command Get-VBoxNetworkAdapter -Module $module.Name
foreach ($parameterName in @('Machine', 'Slot')) {
    if (-not $networkAdapterSnapshotCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxNetworkAdapter must expose the '$parameterName' parameter."
    }
}
if ($networkAdapterSnapshotCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Get-VBoxNetworkAdapter Machine parameter must be a VirtualBoxMachine.'
}
if ($networkAdapterSnapshotCommand.Parameters['Slot'].ParameterType -ne [uint32]) {
    throw 'Get-VBoxNetworkAdapter Slot parameter must be UInt32.'
}

$networkAdapterCommand = Get-Command Get-VBoxNetworkAdapterInterface -Module $module.Name
foreach ($parameterName in @('Machine', 'Slot', 'Connection')) {
    if (-not $networkAdapterCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxNetworkAdapterInterface must expose the '$parameterName' parameter."
    }
}
if ($networkAdapterCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Get-VBoxNetworkAdapterInterface Machine parameter must be a VirtualBoxMachine.'
}
if ($networkAdapterCommand.Parameters['Slot'].ParameterType -ne [uint32]) {
    throw 'Get-VBoxNetworkAdapterInterface Slot parameter must be UInt32.'
}
if ($networkAdapterCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Get-VBoxNetworkAdapterInterface Connection parameter must be a VirtualBoxConnection.'
}

$interfaceCommand = Get-Command Get-VBoxComInterface -Module $module.Name
foreach ($parameterName in @('InputObject', 'InterfaceName', 'ObjectKind', 'Connection')) {
    if (-not $interfaceCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxComInterface must expose the '$parameterName' parameter."
    }
}
if ($interfaceCommand.Parameters['InterfaceName'].ParameterType -ne [string]) {
    throw 'Get-VBoxComInterface InterfaceName parameter must be a string.'
}
if ($interfaceCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Get-VBoxComInterface Connection parameter must be a VirtualBoxConnection.'
}

$inputObjectParameter = $interfaceCommand.Parameters['InputObject']
$acceptsPipelineInput = @($inputObjectParameter.Attributes | Where-Object {
    $_ -is [System.Management.Automation.ParameterAttribute] -and $_.ValueFromPipeline
}).Count -gt 0
if (-not $acceptsPipelineInput) {
    throw 'Get-VBoxComInterface InputObject must accept pipeline input.'
}

$mediumCommand = Get-Command Get-VBoxMedium -Module $module.Name
foreach ($parameterName in @('Machine', 'ControllerName', 'ControllerPort', 'Device')) {
    if (-not $mediumCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxMedium must expose the '$parameterName' parameter."
    }
}
if ($mediumCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Get-VBoxMedium Machine parameter must be a VirtualBoxMachine.'
}
if ($mediumCommand.Parameters['ControllerPort'].ParameterType -ne [int] -or
    $mediumCommand.Parameters['Device'].ParameterType -ne [int]) {
    throw 'Get-VBoxMedium controller port and device parameters must be integers.'
}

$machineParameter = $mediumCommand.Parameters['Machine']
$machineAcceptsPipeline = @($machineParameter.Attributes | Where-Object {
    $_ -is [System.Management.Automation.ParameterAttribute] -and $_.ValueFromPipeline
}).Count -gt 0
if (-not $machineAcceptsPipeline) {
    throw 'Get-VBoxMedium Machine must accept pipeline input.'
}

$convertCommand = Get-Command ConvertTo-VBoxComInterface -Module $module.Name
foreach ($parameterName in @('Pointer', 'InterfaceName', 'Connection')) {
    if (-not $convertCommand.Parameters.ContainsKey($parameterName)) {
        throw "ConvertTo-VBoxComInterface must expose the '$parameterName' parameter."
    }
}
if ($convertCommand.Parameters['Pointer'].ParameterType -ne [IntPtr]) {
    throw 'ConvertTo-VBoxComInterface Pointer parameter must be IntPtr.'
}
if ($convertCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'ConvertTo-VBoxComInterface Connection parameter must be a VirtualBoxConnection.'
}

$connectCommand = Get-Command Connect-VirtualBox -Module $module.Name
if (-not $connectCommand.Parameters.ContainsKey('ApiVersion')) {
    throw 'Connect-VirtualBox must expose the ApiVersion parameter.'
}
if ($connectCommand.Parameters['ApiVersion'].ParameterType -ne [string]) {
    throw 'Connect-VirtualBox ApiVersion parameter must be a string.'
}

$machineCommand = Get-Command Get-VBoxMachine -Module $module.Name
if (-not $machineCommand.Parameters.ContainsKey('State')) {
    throw 'Get-VBoxMachine must expose the State filter parameter.'
}
if ($machineCommand.Parameters['State'].ParameterType -ne [string]) {
    throw 'Get-VBoxMachine State parameter must be a string.'
}

if (-not $machineCommand.Parameters.ContainsKey('OSTypeId')) {
    throw 'Get-VBoxMachine must expose the OSTypeId filter parameter.'
}
if ($machineCommand.Parameters['OSTypeId'].ParameterType -ne [string]) {
    throw 'Get-VBoxMachine OSTypeId parameter must be a string.'
}

if (-not $machineCommand.Parameters.ContainsKey('Id')) {
    throw 'Get-VBoxMachine must expose the Id lookup parameter.'
}
if ($machineCommand.Parameters['Id'].ParameterType -ne [string]) {
    throw 'Get-VBoxMachine Id parameter must be a string.'
}

$createMachineCommand = Get-Command New-VBoxMachine -Module $module.Name
if ($createMachineCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'New-VBoxMachine Connection parameter must be a VirtualBoxConnection.'
}
$registerMachineCommand = Get-Command Register-VBoxMachine -Module $module.Name
if ($registerMachineCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection] -or $registerMachineCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Register-VBoxMachine must accept a VirtualBoxConnection and VirtualBoxMachine.'
}
$machineSummaryCommand = Get-Command Get-VBoxMachineSummary -Module $module.Name
if ($machineSummaryCommand.ScriptBlock.ToString() -notmatch 'VRAMSizeMB\s*=\s*\$Machine\.VRAMSize') {
    throw 'Get-VBoxMachineSummary must project VRAMSizeMB from VirtualBoxMachine.VRAMSize.'
}
$setMachineCommand = Get-Command Set-VBoxMachine -Module $module.Name
if ($setMachineCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Set-VBoxMachine must accept a VirtualBoxMachine.'
}
if (-not $setMachineCommand.Parameters.ContainsKey('VRAMSize')) {
    throw 'Set-VBoxMachine must expose the VRAMSize parameter.'
}
if (-not $setMachineCommand.Parameters.ContainsKey('WhatIf') -or -not $setMachineCommand.Parameters.ContainsKey('Confirm')) {
    throw 'Set-VBoxMachine must support WhatIf and Confirm through ShouldProcess.'
}
$removeMachineCommand = Get-Command Remove-VBoxMachine -Module $module.Name
if ($removeMachineCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine] -or $removeMachineCommand.Parameters['CleanupMode'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachineCleanupMode]) {
    throw 'Remove-VBoxMachine must accept a VirtualBoxMachine and VirtualBoxMachineCleanupMode.'
}
if (-not $removeMachineCommand.Parameters.ContainsKey('WhatIf') -or -not $removeMachineCommand.Parameters.ContainsKey('Confirm')) {
    throw 'Remove-VBoxMachine must support WhatIf and Confirm through ShouldProcess.'
}

$connectionType = [VirtualBox.Runtime.VirtualBoxConnection]
if ($null -eq $connectionType.GetMethod('GetHostUsbDevices')) {
    throw 'VirtualBoxConnection must expose GetHostUsbDevices.'
}
if ($null -eq $connectionType.GetMethod('GetHostUsbDeviceFilters')) {
    throw 'VirtualBoxConnection must expose GetHostUsbDeviceFilters.'
}
if ($null -eq $connectionType.GetMethod('GetHostNetworkInterfaces')) {
    throw 'VirtualBoxConnection must expose GetHostNetworkInterfaces.'
}
$setGuestPropertyCommand = Get-Command Set-VBoxMachineGuestProperty -Module $module.Name
$removeGuestPropertyCommand = Get-Command Remove-VBoxMachineGuestProperty -Module $module.Name
if (-not $setGuestPropertyCommand.Parameters.ContainsKey('Confirm') -or -not $removeGuestPropertyCommand.Parameters.ContainsKey('Confirm')) {
    throw 'Guest property write commands must support ShouldProcess confirmation.'
}
$hostNetworkCommand = Get-Command Get-VBoxHostNetworkInterface -Module $module.Name
if ($hostNetworkCommand.Parameters['Connection'].ParameterType -ne $connectionType) {
    throw 'Get-VBoxHostNetworkInterface Connection parameter must be a VirtualBoxConnection.'
}
$hostUsbCommand = Get-Command Get-VBoxHostUsbDevice -Module $module.Name
if ($hostUsbCommand.Parameters['Connection'].ParameterType -ne $connectionType) {
    throw 'Get-VBoxHostUsbDevice Connection parameter must be a VirtualBoxConnection.'
}
$hostUsbFilterCommand = Get-Command Get-VBoxHostUsbDeviceFilter -Module $module.Name
if ($hostUsbFilterCommand.Parameters['Connection'].ParameterType -ne $connectionType) {
    throw 'Get-VBoxHostUsbDeviceFilter Connection parameter must be a VirtualBoxConnection.'
}
$machineUsbFilterCommand = Get-Command Get-VBoxMachineUsbDeviceFilter -Module $module.Name
if ($machineUsbFilterCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Get-VBoxMachineUsbDeviceFilter Machine parameter must be a VirtualBoxMachine.'
}
$machineNetworkAdapterCommand = Get-Command Get-VBoxMachineNetworkAdapter -Module $module.Name
if ($machineNetworkAdapterCommand.Parameters['Slot'].ParameterType -ne [uint32]) {
    throw 'Get-VBoxMachineNetworkAdapter Slot parameter must be UInt32.'
}

$setNetworkAdapterCommand = Get-Command Set-VBoxMachineNetworkAdapter -Module $module.Name
foreach ($parameterName in @('Machine', 'Slot', 'AdapterType', 'Enabled', 'MACAddress', 'AttachmentType', 'BridgedInterface', 'HostOnlyInterface', 'InternalNetwork', 'NATNetwork', 'GenericDriver', 'CableConnected', 'PromiscuousModePolicy', 'TraceEnabled', 'TraceFile', 'BootPriority', 'BandwidthGroup', 'CloudNetwork', 'HostOnlyNetwork', 'LineSpeed', 'Properties')) {
    if (-not $setNetworkAdapterCommand.Parameters.ContainsKey($parameterName)) {
        throw "Set-VBoxMachineNetworkAdapter must expose the '$parameterName' parameter."
    }
}

$getAdapterPropertyCommand = Get-Command Get-VBoxMachineNetworkAdapterProperty -Module $module.Name
foreach ($parameterName in @('Machine', 'Slot', 'Name')) {
    if (-not $getAdapterPropertyCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxMachineNetworkAdapterProperty must expose the '$parameterName' parameter."
    }
}
$setAdapterPropertyCommand = Get-Command Set-VBoxMachineNetworkAdapterProperty -Module $module.Name
foreach ($parameterName in @('Machine', 'Slot', 'Name', 'Value')) {
    if (-not $setAdapterPropertyCommand.Parameters.ContainsKey($parameterName)) {
        throw "Set-VBoxMachineNetworkAdapterProperty must expose the '$parameterName' parameter."
    }
}

$machineType = [VirtualBox.Runtime.VirtualBoxMachine]
foreach ($propertyName in @('SettingsFilePath', 'SnapshotFolder', 'CPUExecutionCap', 'VRAMSize')) {
    if ($null -eq $machineType.GetProperty($propertyName)) {
        throw "VirtualBoxMachine must expose the '$propertyName' managed property."
    }
}

foreach ($commandName in @('Get-VBoxStorageController', 'Get-VBoxMediumAttachment')) {
    $storageCommand = Get-Command $commandName -Module $module.Name
    if (-not $storageCommand.Parameters.ContainsKey('Machine')) {
        throw "$commandName must expose a Machine pipeline parameter."
    }
    if ($storageCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
        throw "$commandName Machine parameter must be a VirtualBoxMachine."
    }
}

if ($null -eq $machineType.GetMethod('GetStorageControllers') -or $null -eq $machineType.GetMethod('GetMediumAttachments')) {
    throw 'VirtualBoxMachine must expose both managed storage inventory methods.'
}
$storageControllerInterfaceCommand = Get-Command Get-VBoxStorageControllerInterface -Module $module.Name
foreach ($parameterName in @('Machine', 'Name', 'Bus', 'Instance', 'Connection')) {
    if (-not $storageControllerInterfaceCommand.Parameters.ContainsKey($parameterName)) {
        throw "Get-VBoxStorageControllerInterface must expose the '$parameterName' parameter."
    }
}
if ($storageControllerInterfaceCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine]) {
    throw 'Get-VBoxStorageControllerInterface Machine parameter must be a VirtualBoxMachine.'
}
if ($storageControllerInterfaceCommand.Parameters['Name'].ParameterType -ne [string]) {
    throw 'Get-VBoxStorageControllerInterface Name parameter must be a String.'
}
if ($storageControllerInterfaceCommand.Parameters['Bus'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxStorageBus]) {
    throw 'Get-VBoxStorageControllerInterface Bus parameter must be a VirtualBoxStorageBus.'
}
if ($storageControllerInterfaceCommand.Parameters['Instance'].ParameterType -ne [uint32]) {
    throw 'Get-VBoxStorageControllerInterface Instance parameter must be UInt32.'
}
if ($storageControllerInterfaceCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Get-VBoxStorageControllerInterface Connection parameter must be a VirtualBoxConnection.'
}
if (@($storageControllerInterfaceCommand.ParameterSets.Name) -notcontains 'ByName' -or
    @($storageControllerInterfaceCommand.ParameterSets.Name) -notcontains 'ByInstance') {
    throw 'Get-VBoxStorageControllerInterface must expose ByName and ByInstance parameter sets.'
}

$addUsbControllerCommand = Get-Command Add-VBoxMachineUsbController -Module $module.Name
foreach ($parameterName in @('Machine', 'Name', 'Type', 'Connection')) {
    if (-not $addUsbControllerCommand.Parameters.ContainsKey($parameterName)) { throw "Add-VBoxMachineUsbController must expose '$parameterName'." }
}
if ($addUsbControllerCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine] -or
    $addUsbControllerCommand.Parameters['Name'].ParameterType -ne [string] -or
    $addUsbControllerCommand.Parameters['Type'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxUsbControllerType] -or
    $addUsbControllerCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Add-VBoxMachineUsbController parameter types are incorrect.'
}
if (-not $addUsbControllerCommand.Parameters.ContainsKey('WhatIf')) { throw 'Add-VBoxMachineUsbController must support -WhatIf.' }

$getUsbControllerInterfaceCommand = Get-Command Get-VBoxMachineUsbControllerInterface -Module $module.Name
foreach ($parameterName in @('Machine', 'Name', 'Connection')) {
    if (-not $getUsbControllerInterfaceCommand.Parameters.ContainsKey($parameterName)) { throw "Get-VBoxMachineUsbControllerInterface must expose '$parameterName'." }
}
if ($getUsbControllerInterfaceCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine] -or
    $getUsbControllerInterfaceCommand.Parameters['Name'].ParameterType -ne [string] -or
    $getUsbControllerInterfaceCommand.Parameters['Connection'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxConnection]) {
    throw 'Get-VBoxMachineUsbControllerInterface parameter types are incorrect.'
}

$usbControllerCountCommand = Get-Command Get-VBoxMachineUsbControllerCount -Module $module.Name
if ($usbControllerCountCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine] -or
    $usbControllerCountCommand.Parameters['Type'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxUsbControllerType]) {
    throw 'Get-VBoxMachineUsbControllerCount parameter types are incorrect.'
}

$removeUsbControllerCommand = Get-Command Remove-VBoxMachineUsbController -Module $module.Name
foreach ($parameterName in @('Machine', 'Name')) {
    if (-not $removeUsbControllerCommand.Parameters.ContainsKey($parameterName)) { throw "Remove-VBoxMachineUsbController must expose '$parameterName'." }
}
if ($removeUsbControllerCommand.Parameters['Machine'].ParameterType -ne [VirtualBox.Runtime.VirtualBoxMachine] -or
    $removeUsbControllerCommand.Parameters['Name'].ParameterType -ne [string]) {
    throw 'Remove-VBoxMachineUsbController parameter types are incorrect.'
}
if (-not $removeUsbControllerCommand.Parameters.ContainsKey('WhatIf')) { throw 'Remove-VBoxMachineUsbController must support -WhatIf.' }


foreach ($methodName in @('GetConfigurationInfo', 'GetExtraData', 'GetExtraDataKeys', 'GetGroups', 'GetCurrentSnapshotInfo', 'FindSnapshotInfo', 'RestoreSnapshot', 'GetGuestProperty', 'GetGuestProperties', 'GetSharedFolders', 'GetUsbControllers', 'GetUsbControllerInterface', 'AddUsbControllerInterface', 'RemoveUsbController', 'GetUsbControllerCountByType', 'GetNetworkAdapter', 'GetUsbDeviceFilters', 'SetGuestProperty', 'DeleteGuestProperty')) {
    if ($null -eq $machineType.GetMethod($methodName)) {
        throw "VirtualBoxMachine must expose the '$methodName' managed method."
    }
}
$extraDataCommand = Get-Command Get-VBoxMachineExtraData -Module $module.Name
if ($extraDataCommand.Parameters['Machine'].ParameterType -ne $machineType) {
    throw 'Get-VBoxMachineExtraData Machine parameter must be a VirtualBoxMachine.'
}
if ($extraDataCommand.Parameters['Key'].ParameterType -ne [string]) {
    throw 'Get-VBoxMachineExtraData Key parameter must be a string.'
}
$groupsCommand = Get-Command Get-VBoxMachineGroups -Module $module.Name
$snapshotCommand = Get-Command Get-VBoxCurrentSnapshot -Module $module.Name
$findSnapshotCommand = Get-Command Get-VBoxSnapshot -Module $module.Name
$restoreSnapshotCommand = Get-Command Restore-VBoxSnapshot -Module $module.Name
if ($restoreSnapshotCommand.Parameters['Machine'].ParameterType -ne $machineType) {
    throw 'Restore-VBoxSnapshot Machine parameter must be a VirtualBoxMachine.'
}
if (-not $restoreSnapshotCommand.Parameters.ContainsKey('Confirm')) {
    throw 'Restore-VBoxSnapshot must support ShouldProcess confirmation.'
}
if ($findSnapshotCommand.Parameters['Machine'].ParameterType -ne $machineType) {
    throw 'Get-VBoxSnapshot Machine parameter must be a VirtualBoxMachine.'
}
if ($findSnapshotCommand.Parameters['NameOrId'].ParameterType -ne [string]) {
    throw 'Get-VBoxSnapshot NameOrId parameter must be a string.'
}
if ($snapshotCommand.Parameters['Machine'].ParameterType -ne $machineType) {
    throw 'Get-VBoxCurrentSnapshot Machine parameter must be a VirtualBoxMachine.'
}
if ($groupsCommand.Parameters['Machine'].ParameterType -ne $machineType) {
    throw 'Get-VBoxMachineGroups Machine parameter must be a VirtualBoxMachine.'
}

$natEngineGetCommand = Get-Command Get-VBoxMachineNetworkAdapterNatEngine -Module $module.Name
if (-not $natEngineGetCommand.Parameters.ContainsKey('Slot')) {
    throw 'Get-VBoxMachineNetworkAdapterNatEngine must expose the Slot parameter.'
}

$natEngineSetCommand = Get-Command Set-VBoxMachineNetworkAdapterNatEngine -Module $module.Name
if (-not $natEngineSetCommand.Parameters.ContainsKey('Configuration')) {
    throw 'Set-VBoxMachineNetworkAdapterNatEngine must expose the Configuration parameter.'
}
if (-not $natEngineSetCommand.Parameters.ContainsKey('WhatIf')) {
    throw 'Set-VBoxMachineNetworkAdapterNatEngine must support -WhatIf.'
}

$natRedirectAddCommand = Get-Command Add-VBoxMachineNetworkAdapterNatRedirect -Module $module.Name
foreach ($parameterName in @('Protocol', 'HostPort', 'GuestPort')) {
    if (-not $natRedirectAddCommand.Parameters.ContainsKey($parameterName)) {
        throw "Add-VBoxMachineNetworkAdapterNatRedirect must expose the $parameterName parameter."
    }
}
if (-not $natRedirectAddCommand.Parameters.ContainsKey('WhatIf')) {
    throw 'Add-VBoxMachineNetworkAdapterNatRedirect must support -WhatIf.'
}

$natRedirectRemoveCommand = Get-Command Remove-VBoxMachineNetworkAdapterNatRedirect -Module $module.Name
if (-not $natRedirectRemoveCommand.Parameters.ContainsKey('Name')) {
    throw 'Remove-VBoxMachineNetworkAdapterNatRedirect must expose the Name parameter.'
}
if (-not $natRedirectRemoveCommand.Parameters.ContainsKey('WhatIf')) {
    throw 'Remove-VBoxMachineNetworkAdapterNatRedirect must support -WhatIf.'
}

$loadedNames = @([AppDomain]::CurrentDomain.GetAssemblies() | ForEach-Object { $_.GetName().Name })
foreach ($assemblyName in @('VirtualBox.Interop', 'VirtualBox.Runtime')) {
    if ($assemblyName -notin $loadedNames) { throw "Module did not load required assembly '$assemblyName'." }
}
Remove-Module -Name $module.Name -Force
Write-Host "PowerShell module import/export smoke test passed ($($expectedCommands.Count) commands)."

