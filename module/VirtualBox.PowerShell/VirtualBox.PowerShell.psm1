Set-StrictMode -Version Latest

$script:DefaultVirtualBoxConnection = $null

function Initialize-VirtualBoxModule {
    $libraryRoot = Join-Path $PSScriptRoot 'lib/netstandard2.0'
    $interopPath = Join-Path $libraryRoot 'VirtualBox.Interop.dll'
    $runtimePath = Join-Path $libraryRoot 'VirtualBox.Runtime.dll'
    foreach ($assemblyPath in @($interopPath, $runtimePath)) {
        if (-not (Test-Path -LiteralPath $assemblyPath -PathType Leaf)) {
            throw "VirtualBox module dependency is missing: $assemblyPath. Run tools/Build-PowerShellModule.ps1 first."
        }
        $assemblyName = [System.IO.Path]::GetFileNameWithoutExtension($assemblyPath)
        $loaded = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq $assemblyName } | Select-Object -First 1
        if ($null -eq $loaded) { Add-Type -Path $assemblyPath -ErrorAction Stop }
    }
}

function Get-DefaultVirtualBoxConnection {
    if ($null -eq $script:DefaultVirtualBoxConnection) {
        throw 'No default VirtualBox connection exists. Run Connect-VirtualBox first or pass -Connection.'
    }
    return $script:DefaultVirtualBoxConnection
}

function Connect-VirtualBox {
    [CmdletBinding()]
    param(
        [Parameter()]
        [ValidateNotNullOrEmpty()]
        [string]$ApiVersion = '7.2.24',
        [switch]$NoDefault
    )
    $connection = [VirtualBox.Runtime.VirtualBoxConnection]::Connect($ApiVersion)
    if (-not $NoDefault) { $script:DefaultVirtualBoxConnection = $connection }
    Write-Output $connection
}

function Disconnect-VirtualBox {
    [CmdletBinding()]
    param([Parameter(ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $Connection.Dispose()
        if ([object]::ReferenceEquals($Connection, $script:DefaultVirtualBoxConnection)) { $script:DefaultVirtualBoxConnection = $null }
    }
}

function Get-VBoxVersion {
    [CmdletBinding()]
    param([VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    [pscustomobject]@{ Version = $Connection.Version; Connection = $Connection }
}

function Get-VBoxComInterface {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)]
        [ValidateNotNull()]
        [object]$InputObject,
        [Parameter(Mandatory=$true)]
        [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')]
        [string]$InterfaceName,
        [Parameter()]
        [ValidateSet('Root','Host','SystemProperties')]
        [string]$ObjectKind = 'Root',
        [Parameter()]
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($InputObject -is [VirtualBox.Runtime.VirtualBoxConnection]) {
            $resolvedConnection = $InputObject
        } elseif ($null -ne $Connection) {
            $resolvedConnection = $Connection
        } else {
            $resolvedConnection = Get-DefaultVirtualBoxConnection
        }

        $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($resolvedConnection.Version)
        $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
            Select-Object -First 1
        if ($null -eq $interopAssembly) {
            throw 'VirtualBox.Interop is not loaded. Import the VirtualBox.PowerShell module and build its module payload first.'
        }

        $interfaceTypeName = $profile.InteropNamespace + '.' + $InterfaceName
        $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
        if ($null -eq $interfaceType) {
            throw "Interface '$InterfaceName' does not exist in the selected VirtualBox $($profile.Major).$($profile.Minor) interop contract."
        }
        if (-not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
            $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
            throw "Type '$InterfaceName' is not a generated COM interface with an explicit Guid attribute."
        }

        $runtimeAssembly = [VirtualBox.Runtime.VirtualBoxConnection].Assembly
        $leaseDefinition = $runtimeAssembly.GetType('VirtualBox.Runtime.ComObjectLease`1', $true)
        $closedLeaseType = $leaseDefinition.MakeGenericType(@($interfaceType))
        $methodName = $null

        if ($InputObject -is [VirtualBox.Runtime.VirtualBoxConnection]) {
            $methodName = switch ($ObjectKind) {
                'Root' { 'GetRootInterface' }
                'Host' { 'GetHostInterface' }
                'SystemProperties' { 'GetSystemPropertiesInterface' }
            }
        } elseif ($InputObject -is [VirtualBox.Runtime.VirtualBoxMachine] -or
                  $InputObject -is [VirtualBox.Runtime.VirtualBoxMedium] -or
                  $InputObject -is [VirtualBox.Runtime.VirtualBoxProgress]) {
            if ($ObjectKind -ne 'Root') {
                throw '-ObjectKind can only be used when -InputObject is a VirtualBoxConnection.'
            }
            $methodName = 'GetInterface'
        } elseif ($InputObject.GetType().IsGenericType -and
                  $InputObject.GetType().GetGenericTypeDefinition() -eq $leaseDefinition) {
            if ($ObjectKind -ne 'Root') {
                throw '-ObjectKind can only be used when -InputObject is a VirtualBoxConnection.'
            }
            $methodName = 'QueryInterface'
        } else {
            if ($ObjectKind -ne 'Root') {
                throw '-ObjectKind can only be used when -InputObject is a VirtualBoxConnection.'
            }
        }

        if ($null -eq $methodName) {
            $fromObject = $closedLeaseType.GetMethod('FromObject', [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Static)
            try {
                $lease = $fromObject.Invoke($null, [object[]]@($InputObject))
                Write-Output -NoEnumerate $lease
            } catch [System.Reflection.TargetInvocationException] {
                if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
                throw
            }
        } else {
            $method = $InputObject.GetType().GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance) |
                Where-Object { $_.Name -eq $methodName -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq 0 } |
                Select-Object -First 1
            if ($null -eq $method) {
                throw "Input object does not expose the required typed interface operation '$methodName'."
            }
            $typedMethod = $method.MakeGenericMethod(@($interfaceType))
            try {
                $lease = $typedMethod.Invoke($InputObject, [object[]]@())
                Write-Output -NoEnumerate $lease
            } catch [System.Reflection.TargetInvocationException] {
                if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
                throw
            }
        }
    }
}

function Get-VBoxMachine {
    [CmdletBinding(DefaultParameterSetName='All')]
    param(
        [Parameter(Mandatory=$true,ParameterSetName='ByName')][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true,ParameterSetName='ById')][ValidateNotNullOrEmpty()][string]$Id,
        [Parameter()][ValidateNotNullOrEmpty()][string]$State,
        [Parameter()][ValidateNotNullOrEmpty()][string]$OSTypeId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $machines = if ($PSCmdlet.ParameterSetName -eq 'ByName') {
        @($Connection.FindMachine($Name))
    } else {
        @($Connection.GetMachines())
    }
    if ($PSCmdlet.ParameterSetName -eq 'ById') {
        $machines = @($machines | Where-Object { [string]$_.Id -eq $Id })
    }
    if ($PSBoundParameters.ContainsKey('State')) {
        $machines = @($machines | Where-Object { [string]$_.State -eq $State })
    }
    if ($PSBoundParameters.ContainsKey('OSTypeId')) {
        $machines = @($machines | Where-Object { [string]$_.OSTypeId -eq $OSTypeId })
    }
    $machines
}

function New-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$OSTypeId,
        [string]$SettingsFile,
        [string[]]$Group = @(),
        [string]$Flags = '',
        [ValidateSet('Host','X86','ARM')][string]$PlatformArchitecture = 'Host',
        [string]$EncryptionCipher,
        [string]$EncryptionPasswordId,
        [System.Security.SecureString]$EncryptionPassword,
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    if ($PSCmdlet.ShouldProcess($Name, 'Create unregistered virtual machine')) {
        $options = [VirtualBox.Runtime.VirtualBoxMachineCreateOptions]::new(
            $Name, $OSTypeId, $SettingsFile, $Group, $Flags,
            [VirtualBox.Runtime.VirtualBoxPlatformArchitecture]$PlatformArchitecture,
            $EncryptionCipher, $EncryptionPasswordId, $EncryptionPassword)
        $Connection.CreateMachine($options)
    }
}

function Open-VBoxMachine {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$SettingsFile,
        [System.Security.SecureString]$Password,
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.OpenMachine($SettingsFile, $Password)
}

function Register-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($Machine.Name, 'Register virtual machine')) {
            $Connection.RegisterMachine($Machine)
            $Machine
        }
    }
}

function Set-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [string]$Name,
        [AllowEmptyString()][string]$Description,
        [string]$OSTypeId,
        [uint32]$CPUCount,
        [uint32]$MemorySize,
        [uint32]$VRAMSize,
        [ValidateRange(1,100)][uint32]$CPUExecutionCap,
        [AllowEmptyString()][string]$SnapshotFolder,
        [string[]]$Groups,
        [switch]$PassThru
    )
    process {
        $changes = @('Name','Description','OSTypeId','CPUCount','MemorySize','VRAMSize','CPUExecutionCap','SnapshotFolder','Groups') | Where-Object { $PSBoundParameters.ContainsKey($_) }
        if ($changes.Count -eq 0) {
            if ($PassThru) { $Machine }
        }
        else {
            $action = "Update machine settings: $($changes -join ', ')"
            if ($PSCmdlet.ShouldProcess($Machine.Name, $action)) {
                if ($PSBoundParameters.ContainsKey('Name')) { $Machine.SetName($Name) }
                if ($PSBoundParameters.ContainsKey('Description')) { $Machine.SetDescription($Description) }
                if ($PSBoundParameters.ContainsKey('OSTypeId')) { $Machine.SetOSTypeId($OSTypeId) }
                if ($PSBoundParameters.ContainsKey('CPUCount')) { $Machine.SetCPUCount($CPUCount) }
                if ($PSBoundParameters.ContainsKey('MemorySize')) { $Machine.SetMemorySize($MemorySize) }
                if ($PSBoundParameters.ContainsKey('VRAMSize')) { $Machine.SetVRAMSize($VRAMSize) }
                if ($PSBoundParameters.ContainsKey('CPUExecutionCap')) { $Machine.SetCPUExecutionCap($CPUExecutionCap) }
                if ($PSBoundParameters.ContainsKey('SnapshotFolder')) { $Machine.SetSnapshotFolder($SnapshotFolder) }
                if ($PSBoundParameters.ContainsKey('Groups')) { $Machine.SetGroups($Groups) }
                $Machine.SaveSettings()
                if ($PassThru) { $Machine }
            }
        }
    }
}

function Remove-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [VirtualBox.Runtime.VirtualBoxMachineCleanupMode]$CleanupMode = [VirtualBox.Runtime.VirtualBoxMachineCleanupMode]::UnregisterOnly
    )
    process {
        $action = "Unregister machine and delete configuration (cleanup mode: $CleanupMode)"
        if ($PSCmdlet.ShouldProcess($Machine.Name, $action)) {
            $Machine.UnregisterAndDeleteConfig($CleanupMode)
        }
    }
}

function Get-VBoxStorageControllerInterface {
    <#
    .SYNOPSIS
    Gets a disposable, release-matched COM interface lease for a machine storage controller.
    .DESCRIPTION
    Resolves IStorageController from the selected VirtualBox release and returns an independently owned COM lease.
    Identify a controller by its name or by its storage bus and instance number. Dispose the returned lease.
    #>
    [CmdletBinding(DefaultParameterSetName='ByName')]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true, ParameterSetName='ByName')]
        [ValidateNotNullOrEmpty()]
        [string]$Name,
        [Parameter(Mandatory=$true, ParameterSetName='ByInstance')]
        [VirtualBox.Runtime.VirtualBoxStorageBus]$Bus,
        [Parameter(Mandatory=$true, ParameterSetName='ByInstance')]
        [uint32]$Instance,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )

    $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($Connection.Version)
    $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
        Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
        Select-Object -First 1
    if ($null -eq $interopAssembly) { throw 'VirtualBox.Interop is not loaded.' }

    $interfaceTypeName = $profile.InteropNamespace + '.IStorageController'
    $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
    if ($null -eq $interfaceType -or -not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
        $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
        throw "The selected release does not expose a generated IStorageController COM interface ('$interfaceTypeName')."
    }

    $parameterCount = if ($PSCmdlet.ParameterSetName -eq 'ByName') { 1 } else { 2 }
    $accessor = [VirtualBox.Runtime.VirtualBoxMachine].GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance) |
        Where-Object { $_.Name -eq 'GetStorageControllerInterface' -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq $parameterCount } |
        Select-Object -First 1
    if ($null -eq $accessor) { throw 'The runtime does not expose the requested typed storage-controller interface accessor.' }

    $typedAccessor = $accessor.MakeGenericMethod(@($interfaceType))
    if ($PSCmdlet.ParameterSetName -eq 'ByName') {
        $arguments = [object[]]@($Name)
    } else {
        $arguments = [object[]]@($Bus, $Instance)
    }
    try { $lease = $typedAccessor.Invoke($Machine, $arguments) }
    catch [System.Reflection.TargetInvocationException] {
        if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
        throw
    }
    Write-Output -NoEnumerate $lease
}

function Get-VBoxStorageController {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetStorageControllers() }
}

function ConvertTo-VBoxComInterface {
    <#
    .SYNOPSIS
    Converts an owned raw COM interface pointer into a disposable, typed lease.
    .DESCRIPTION
    Consumes exactly one owned COM interface reference for every non-zero pointer supplied on Windows, including when interface validation or marshalling fails. Use pointers returned by generated COM methods with an interface out parameter. Do not pass borrowed pointers or release the pointer after calling this command.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [IntPtr]$Pointer,
        [Parameter(Mandatory=$true)]
        [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')]
        [string]$InterfaceName,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )

    if ($Pointer -eq [IntPtr]::Zero) {
        throw 'The COM interface pointer is null.'
    }
    if ([Environment]::OSVersion.Platform -ne [System.PlatformID]::Win32NT) {
        throw 'COM interface pointers can only be converted on Windows.'
    }

    $ownershipTransferred = $false
    $rawObject = $null
    try {
        $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($Connection.Version)
        $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
            Select-Object -First 1
        if ($null -eq $interopAssembly) {
            throw 'VirtualBox.Interop is not loaded. Import the VirtualBox.PowerShell module and build its module payload first.'
        }

        $interfaceTypeName = $profile.InteropNamespace + '.' + $InterfaceName
        $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
        if ($null -eq $interfaceType) {
            throw "Interface '$InterfaceName' does not exist in the selected VirtualBox $($profile.Major).$($profile.Minor) interop contract."
        }
        if (-not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
            $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
            throw "Type '$InterfaceName' is not a generated COM interface with an explicit Guid attribute."
        }

        $runtimeAssembly = [VirtualBox.Runtime.VirtualBoxConnection].Assembly
        $leaseDefinition = $runtimeAssembly.GetType('VirtualBox.Runtime.ComObjectLease`1', $true)
        $closedLeaseType = $leaseDefinition.MakeGenericType(@($interfaceType))
        $marshallerType = [VirtualBox.Runtime.ComObjectMarshaller]
        $fromOwnedMethod = $marshallerType.GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Static) |
            Where-Object {
                $_.Name -eq 'FromOwnedIUnknown' -and $_.IsGenericMethodDefinition -and
                $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType -eq [IntPtr]
            } |
            Select-Object -First 1
        if ($null -eq $fromOwnedMethod) {
            throw 'The runtime does not expose the owned COM interface pointer converter.'
        }

        $typedFromOwnedMethod = $fromOwnedMethod.MakeGenericMethod(@($interfaceType))
        $ownershipTransferred = $true
        $rawObject = $typedFromOwnedMethod.Invoke($null, [object[]]@($Pointer))
        try {
            $lease = [Activator]::CreateInstance($closedLeaseType, [object[]]@($rawObject))
        } catch {
            [VirtualBox.Runtime.ComObjectMarshaller]::Release($rawObject)
            $rawObject = $null
            throw
        }
        Write-Output -NoEnumerate $lease
    } catch [System.Reflection.TargetInvocationException] {
        if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
        throw
    } finally {
        if (-not $ownershipTransferred) {
            [System.Runtime.InteropServices.Marshal]::Release($Pointer) | Out-Null
        }
    }
}

function Get-VBoxNetworkAdapter {
    <#
    .SYNOPSIS
    Gets a release-neutral configuration snapshot for one machine network adapter slot.
    .DESCRIPTION
    Returns an immutable VirtualBoxNetworkAdapter snapshot. Use Get-VBoxNetworkAdapterInterface only when direct access to the generated COM interface is required.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [uint32]$Slot
    )

    $Machine.GetNetworkAdapter($Slot)
}

function Get-VBoxNetworkAdapterInterface {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($Connection.Version)
    $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
        Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
        Select-Object -First 1
    if ($null -eq $interopAssembly) { throw 'VirtualBox.Interop is not loaded.' }
    $interfaceTypeName = $profile.InteropNamespace + '.INetworkAdapter'
    $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
    if ($null -eq $interfaceType -or -not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
        $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
        throw "The selected release does not expose generated INetworkAdapter ('$interfaceTypeName')."
    }
    $accessor = [VirtualBox.Runtime.VirtualBoxMachine].GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance) |
        Where-Object { $_.Name -eq 'GetNetworkAdapterInterface' -and $_.IsGenericMethodDefinition } |
        Select-Object -First 1
    if ($null -eq $accessor) { throw 'The runtime has no typed network-adapter interface accessor.' }
    $typedAccessor = $accessor.MakeGenericMethod(@($interfaceType))
    try { $lease = $typedAccessor.Invoke($Machine, [object[]]@($Slot)) }
    catch [System.Reflection.TargetInvocationException] {
        if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
        throw
    }
    Write-Output -NoEnumerate $lease
}

function Get-VBoxMedium {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [ValidateNotNullOrEmpty()]
        [string]$ControllerName,
        [Parameter(Mandatory=$true)]
        [ValidateRange(0, [int]::MaxValue)]
        [int]$ControllerPort,
        [Parameter(Mandatory=$true)]
        [ValidateRange(0, [int]::MaxValue)]
        [int]$Device
    )
    process { $Machine.GetMedium($ControllerName, $ControllerPort, $Device) }
}

function Get-VBoxRegisteredMedium {
    [CmdletBinding(DefaultParameterSetName='List')]
    param(
        [Parameter(Mandatory=$true,ParameterSetName='ById')]
        [ValidateNotNullOrEmpty()]
        [string]$Id,
        [Parameter(ParameterSetName='List')]
        [ValidateSet('HardDisk','DVD','Floppy')]
        [string]$DeviceType,
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    if ($PSCmdlet.ParameterSetName -eq 'ById') {
        $Connection.FindMedium($Id)
    }
    elseif ($PSBoundParameters.ContainsKey('DeviceType')) {
        $deviceTypeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxDeviceType], $DeviceType, $true)
        $Connection.GetMedia($deviceTypeValue)
    }
    else {
        $Connection.GetMedia()
    }
}

function Get-VBoxMediumAttachment {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetMediumAttachments() }
}

function Start-VBoxMachine {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [ValidateSet('headless','gui','sdl')][string]$Frontend = 'headless',
        [string[]]$EnvironmentChange = @()
    )
    process { $Machine.Launch($Frontend, $EnvironmentChange) }
}

function Stop-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Power off virtual machine')) { $Machine.PowerDown() } }
}

function Suspend-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Pause virtual machine')) { $Machine.Pause() } }
}

function Resume-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Resume virtual machine')) { $Machine.Resume() } }
}

function Reset-VBoxMachine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Reset virtual machine')) { $Machine.Reset() } }
}

function Send-VBoxPowerButton {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Send ACPI power button event')) { $Machine.SendPowerButton() } }
}

function Send-VBoxSleepButton {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Send ACPI sleep button event')) { $Machine.SendSleepButton() } }
}

function Save-VBoxMachineState {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, 'Save virtual machine state')) { $Machine.SaveState() } }
}

function New-VBoxSnapshot {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [string]$Description = '',
        [switch]$Pause
    )
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, "Create snapshot '$Name'")) { $Machine.TakeSnapshot($Name, $Description, [bool]$Pause) } }
}

function Remove-VBoxSnapshot {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$SnapshotId
    )
    process { if ($PSCmdlet.ShouldProcess($Machine.Name, "Delete snapshot '$SnapshotId'")) { $Machine.DeleteSnapshot($SnapshotId) } }
}

function Wait-VBoxOperation {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)]$Operation,
        [ValidateRange(-1,2147483647)][int]$TimeoutMilliseconds = -1
    )
    process {
        $progress = if ($Operation -is [VirtualBox.Runtime.VirtualBoxSnapshotOperation]) { $Operation.Progress } else { $Operation }
        if ($progress -isnot [VirtualBox.Runtime.VirtualBoxProgress]) { throw 'Operation must be a VirtualBoxProgress or VirtualBoxSnapshotOperation returned by this module.' }
        try { $progress.WaitForCompletion($TimeoutMilliseconds) }
        catch [System.TimeoutException] { throw }
        catch { if ($progress.IsCompleted) { $Operation.Dispose() }; throw }
        $result = [pscustomobject]@{
            Completed = $progress.IsCompleted
            Percent = $progress.Percent
            Description = $progress.Description
            SnapshotId = if ($Operation -is [VirtualBox.Runtime.VirtualBoxSnapshotOperation]) { $Operation.SnapshotId } else { $null }
        }
        $Operation.Dispose()
        $result
    }
}

function Get-VBoxHost {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostObject()
}

function Get-VBoxSystemProperties {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetSystemPropertiesObject()
}

function Find-VBoxHostUsbDeviceById {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Id,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostUsbDeviceById($Id)
}

function Find-VBoxHostUsbDeviceByAddress {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Address,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostUsbDeviceByAddress($Address)
}

function Find-VBoxHostNetworkInterfaceByName {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostNetworkInterfaceByName($Name)
}

function Find-VBoxHostNetworkInterfaceById {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Id,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostNetworkInterfaceById($Id)
}

function Find-VBoxHostNetworkInterfacesOfType {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxHostNetworkInterfaceType]$InterfaceType,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostNetworkInterfacesOfType($InterfaceType)
}

function Find-VBoxHostDVDDrive {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostDVDDrive($Name)
}

function Find-VBoxHostFloppyDrive {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.FindHostFloppyDrive($Name)
}

function Get-VBoxHostInfo {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostInfo()
}

function Get-VBoxHostUpdateAgentInfo {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentKind]$Kind,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::GetHostUpdateAgentInfo($Connection, $Kind)
}

function Invoke-VBoxHostUpdateAgentOperation {
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentKind]$Kind,
        [Parameter(Mandatory=$true)][ValidateSet('CheckFor','Download','Install','Rollback')][string]$Operation,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    if ($PSCmdlet.ShouldProcess("$Kind update agent", $Operation)) {
        switch ($Operation) {
            'CheckFor' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::CheckForHostUpdates($Connection, $Kind) }
            'Download' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::DownloadHostUpdates($Connection, $Kind) }
            'Install' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::InstallHostUpdates($Connection, $Kind) }
            'Rollback' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::RollbackHostUpdates($Connection, $Kind) }
        }
    }
}

function Set-VBoxHostUpdateAgent {
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='Medium', DefaultParameterSetName='Enabled')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentKind]$Kind,
        [Parameter(Mandatory=$true, ParameterSetName='Enabled')][bool]$Enabled,
        [Parameter(Mandatory=$true, ParameterSetName='CheckFrequency')][uint32]$CheckFrequency,
        [Parameter(Mandatory=$true, ParameterSetName='Channel')][VirtualBox.Runtime.VirtualBoxUpdateChannel]$Channel,
        [Parameter(Mandatory=$true, ParameterSetName='RepositoryUrl')][string]$RepositoryUrl,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    if ($PSCmdlet.ShouldProcess("$Kind update agent", "Set $($PSCmdlet.ParameterSetName)")) {
        switch ($PSCmdlet.ParameterSetName) {
            'Enabled' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::SetHostUpdateAgentEnabled($Connection, $Kind, $Enabled) }
            'CheckFrequency' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::SetHostUpdateAgentCheckFrequency($Connection, $Kind, $CheckFrequency) }
            'Channel' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::SetHostUpdateAgentChannel($Connection, $Kind, $Channel) }
            'RepositoryUrl' { [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::SetHostUpdateAgentRepositoryUrl($Connection, $Kind, $RepositoryUrl) }
        }
    }
}


function Get-VBoxHostAudioDeviceProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$DeviceId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Key,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostAudioDeviceProperty($DeviceId, $Key)
}

function Get-VBoxHostProcessorSpeed {
    [CmdletBinding()]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter()][uint32]$CpuId = 0
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostProcessorSpeed($CpuId)
}

function Get-VBoxHostProcessorDescription {
    [CmdletBinding()]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter()][uint32]$CpuId = 0
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostProcessorDescription($CpuId)
}

function Test-VBoxHostProcessorFeature {
    [CmdletBinding()]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxProcessorFeature]$Feature
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.IsHostProcessorFeatureSupported($Feature)
}

function New-VBoxHostMacAddress {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GenerateHostMacAddress()
}

function Get-VBoxHostUtcTime {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostUtcTime()
}

function Get-VBoxHostArchitecture {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostArchitecture()
}

function Get-VBoxHostProcessorCpuidLeaf {
    [CmdletBinding()]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter()][uint32]$CpuId = 0,
        [Parameter()][uint32]$Leaf = 0,
        [Parameter()][uint32]$SubLeaf = 0
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetHostProcessorCpuidLeaf($CpuId, $Leaf, $SubLeaf)
}

function Test-VBoxHostExecutionEngineSupport {
    [CmdletBinding()]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxCpuArchitecture]$Architecture,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxVmExecutionEngine]$Engine
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.IsHostExecutionEngineSupported($Architecture, $Engine)
}


function Get-VBoxSystemPropertiesInfo {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $Connection.GetSystemPropertiesInfo()
}

function New-VBoxGuestSession {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachineSession]$MachineSession,
        [Parameter(Mandatory=$true)][System.Management.Automation.PSCredential]$Credential,
        [Parameter()][AllowEmptyString()][string]$Domain='',
        [Parameter()][ValidateNotNullOrEmpty()][string]$SessionName='VirtualBox PowerShell'
    )
    process {
        if($PSCmdlet.ShouldProcess($Credential.UserName,'Create authenticated guest session')) {
            $password=$Credential.GetNetworkCredential().Password
            try { $MachineSession.CreateGuestSession($Credential.UserName,$password,$Domain,$SessionName) }
            finally { $password=$null }
        }
    }
}

function New-VBoxGuestTemporaryDirectory {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateScript({ $_.IndexOf('X') -ge 0 })][string]$TemplateName,
        [Parameter()][AllowEmptyString()][string]$Path = '',
        [Parameter()][uint32]$Mode = 448,
        [Parameter()][switch]$Secure
    )
    process { if ($PSCmdlet.ShouldProcess($Path, "Create guest temporary directory from '$TemplateName'")) { $Session.CreateTemporaryDirectory($TemplateName, $Path, $Mode, $Secure.IsPresent) } }
}

function Test-VBoxGuestFileSystemObject {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][switch]$FollowSymlinks
    )
    process { $Session.FileSystemObjectExists($Path, $FollowSymlinks.IsPresent) }
}

function Set-VBoxGuestEnvironmentVariable {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,[Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,[Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value)
    process { if ($PSCmdlet.ShouldProcess($Name, 'Schedule guest environment variable')) { $Session.ScheduleEnvironmentVariable($Name, $Value) } }
}

function Remove-VBoxGuestEnvironmentVariable {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,[Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name)
    process { if ($PSCmdlet.ShouldProcess($Name, 'Remove scheduled guest environment variable')) { $Session.UnscheduleEnvironmentVariable($Name) } }
}

function Get-VBoxGuestBaseEnvironmentVariable {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,[Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name)
    process { $Session.GetBaseEnvironmentVariable($Name) }
}

function Test-VBoxGuestBaseEnvironmentVariable {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,[Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name)
    process { $Session.BaseEnvironmentVariableExists($Name) }
}

function Read-VBoxGuestFile {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][ValidateRange(1,4294967295)][uint32]$BufferSize = 65536,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { Write-Output -NoEnumerate ($Session.ReadFile($Path, $BufferSize, $TimeoutMilliseconds)) }
}

function Write-VBoxGuestFile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][byte[]]$Contents,
        [Parameter()][uint32]$CreationMode = 0,
        [Parameter()][ValidateRange(1,4294967295)][uint32]$BufferSize = 65536,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { if ($PSCmdlet.ShouldProcess($Path, "Write $($Contents.Length) bytes to guest file")) { $Session.WriteFile($Path, $Contents, $CreationMode, $BufferSize, $TimeoutMilliseconds) } }
}

function New-VBoxGuestSymbolicLink {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Target,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestSymbolicLinkType]$Type = [VirtualBox.Runtime.VirtualBoxGuestSymbolicLinkType]::Unknown
    )
    process { if ($PSCmdlet.ShouldProcess($Path, "Create guest symbolic link to '$Target'")) { $Session.CreateSymbolicLink($Path, $Target, $Type) } }
}

function Test-VBoxGuestSymbolicLink {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.SymbolicLinkExists($Path) }
}

function Get-VBoxGuestSymbolicLinkTarget {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.ReadSymbolicLink($Path) }
}

function Rename-VBoxGuestFileSystemObject {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NewPath,
        [Parameter()][switch]$Replace
    )
    process {
        $action = if ($Replace) { 'Rename guest filesystem object and replace destination' } else { 'Rename guest filesystem object' }
        if ($PSCmdlet.ShouldProcess($NewPath, $action)) { $Session.RenameFileSystemObject($Path, $NewPath, $Replace.IsPresent) }
    }
}

function Copy-VBoxGuestFileSystemObjectsFromGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string[]]$Sources,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][string[]]$Filters,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][string[]]$Flags,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Destination
    )
    process { if ($PSCmdlet.ShouldProcess($Destination, 'Copy guest filesystem objects to host')) { $Session.CopyFromGuest($Sources, $Filters, $Flags, $Destination) } }
}

function Copy-VBoxGuestFileSystemObjectsToGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string[]]$Sources,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][string[]]$Filters,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][string[]]$Flags,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Destination
    )
    process { if ($PSCmdlet.ShouldProcess($Destination, 'Copy host filesystem objects to guest')) { $Session.CopyToGuest($Sources, $Filters, $Flags, $Destination) } }
}

function Copy-VBoxGuestFile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$SourcePath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$DestinationPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestFileCopyOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestFileCopyOptions]::None
    )
    process {
        if ($PSCmdlet.ShouldProcess($DestinationPath, 'Copy guest file')) {
            $Session.CopyFile($SourcePath, $DestinationPath, $Options)
        }
    }
}

function Copy-VBoxGuestDirectory {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$SourcePath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$DestinationPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]::None
    )
    process {
        if ($PSCmdlet.ShouldProcess($DestinationPath, 'Copy guest directory')) {
            $Session.CopyDirectory($SourcePath, $DestinationPath, $Options)
        }
    }
}

function Move-VBoxGuestFileSystemObject {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Destination,
        [Parameter()][switch]$Replace,
        [Parameter()][switch]$FollowLinks,
        [Parameter()][switch]$AllowDirectoryMoves
    )
    process {
        $options = [VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]::None
        if ($Replace) { $options = $options -bor [VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]::Replace }
        if ($FollowLinks) { $options = $options -bor [VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]::FollowLinks }
        if ($AllowDirectoryMoves) { $options = $options -bor [VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]::AllowDirectoryMoves }
        $action = if ($Replace) { 'Move guest filesystem object and replace destination' } else { 'Move guest filesystem object' }
        if ($PSCmdlet.ShouldProcess($Destination, $action)) { $Session.MoveFileSystemObject($Path, $Destination, $options) }
    }
}

function Get-VBoxGuestDirectoryEntry {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][AllowEmptyString()][string]$Filter = '*'
    )
    process { $Session.GetDirectoryContents($Path, $Filter) }
}

function Get-VBoxGuestFileInformation {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][switch]$NoFollowSymlinks
    )
    process { $Session.GetFileInformation($Path, -not $NoFollowSymlinks.IsPresent) }
}

function Get-VBoxGuestFileSystemInformation {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.GetFileSystemInformation($Path) }
}

function Remove-VBoxGuestFileSystemObjects {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string[]]$Path
    )
    process {
        $target = $Path -join ', '
        if ($PSCmdlet.ShouldProcess($target, 'Remove guest filesystem objects')) {
            $Session.RemoveFileSystemObjects($Path)
        }
    }
}

function Move-VBoxGuestFileSystemObjects {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string[]]$SourcePath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$DestinationPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestFileSystemObjectMoveOptions]::None
    )
    process {
        $target = ($SourcePath -join ', ') + ' -> ' + $DestinationPath
        if ($PSCmdlet.ShouldProcess($target, 'Move guest filesystem objects')) {
            $Session.MoveFileSystemObjects($SourcePath, $DestinationPath, $Options)
        }
    }
}

function Copy-VBoxGuestFileSystemObjects {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string[]]$SourcePath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$DestinationPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestFileCopyOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestFileCopyOptions]::None
    )
    process {
        $target = ($SourcePath -join ', ') + ' -> ' + $DestinationPath
        if ($PSCmdlet.ShouldProcess($target, 'Copy guest filesystem objects')) {
            $Session.CopyFileSystemObjects($SourcePath, $DestinationPath, $Options)
        }
    }
}

function Set-VBoxGuestFileSystemObjectAcl {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][AllowEmptyString()][string]$Acl = '',
        [Parameter()][uint32]$Mode = 0,
        [Parameter()][switch]$FollowSymlinks
    )
    process {
        if ($PSCmdlet.ShouldProcess($Path, 'Set guest filesystem object ACL')) {
            $Session.SetFileSystemObjectAcl($Path, $FollowSymlinks.IsPresent, $Acl, $Mode)
        }
    }
}


function New-VBoxGuestDirectory {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][uint32]$Mode = 511,
        [Parameter()][switch]$CreateParents
    )
    process { if ($PSCmdlet.ShouldProcess($Path, 'Create guest directory')) { $Session.CreateDirectory($Path, $Mode, $CreateParents.IsPresent) } }
}

function Remove-VBoxGuestDirectory {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][switch]$Recurse
    )
    process {
        $action = if ($Recurse) { 'Recursively remove guest directory' } else { 'Remove empty guest directory' }
        if ($PSCmdlet.ShouldProcess($Path, $action)) {
            if ($Recurse) { $Session.RemoveDirectoryRecursive($Path) } else { $Session.RemoveDirectory($Path) }
        }
    }
}

function Remove-VBoxGuestFileSystemObject {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { if ($PSCmdlet.ShouldProcess($Path, 'Remove guest filesystem object')) { $Session.RemoveFileSystemObject($Path) } }
}

function Copy-VBoxGuestFileFromGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$GuestPath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$HostPath
    )
    process {
        if ($PSCmdlet.ShouldProcess($HostPath, 'Copy file from guest')) { $Session.CopyFileFromGuest($GuestPath, $HostPath) }
    }
}

function Copy-VBoxGuestFileToGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$HostPath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$GuestPath
    )
    process {
        if ($PSCmdlet.ShouldProcess($GuestPath, 'Copy file to guest')) { $Session.CopyFileToGuest($HostPath, $GuestPath) }
    }
}

function Copy-VBoxGuestDirectoryFromGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$GuestPath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$HostPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]::None
    )
    process {
        if ($PSCmdlet.ShouldProcess($HostPath, 'Copy directory from guest')) { $Session.CopyDirectoryFromGuest($GuestPath, $HostPath, $Options) }
    }
}

function Copy-VBoxGuestDirectoryToGuest {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$HostPath,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$GuestPath,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]$Options = [VirtualBox.Runtime.VirtualBoxGuestDirectoryCopyOptions]::None
    )
    process {
        if ($PSCmdlet.ShouldProcess($GuestPath, 'Copy directory to guest')) { $Session.CopyDirectoryToGuest($HostPath, $GuestPath, $Options) }
    }
}

function Wait-VBoxGuestProcess {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Process.WaitForExit($TimeoutMilliseconds) }
}

function Stop-VBoxGuestProcess {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process)
    process {
        if ($PSCmdlet.ShouldProcess([string]$Process.ProcessId, 'Terminate guest process')) { $Process.Terminate() }
    }
}

function Start-VBoxGuestProcess {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExecutablePath,
        [Parameter()][string[]]$ArgumentList = @(),
        [Parameter()][string]$WorkingDirectory,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestProcessOutputOptions]$OutputOptions = [VirtualBox.Runtime.VirtualBoxGuestProcessOutputOptions]::None,
        [Parameter()][AllowEmptyCollection()][string[]]$Environment = @(),
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]$CreationOptions = [VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]::None
    )
    process {
        if ($PSCmdlet.ShouldProcess($ExecutablePath, 'Start guest process')) {
            $Session.StartProcess($ExecutablePath, $ArgumentList, $WorkingDirectory, $TimeoutMilliseconds, $OutputOptions, $Environment, $CreationOptions)
        }
    }
}

function Start-VBoxGuestProcessEx {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExecutablePath,
        [Parameter()][string[]]$ArgumentList = @(),
        [Parameter()][string]$WorkingDirectory,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000,
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestProcessOutputOptions]$OutputOptions = [VirtualBox.Runtime.VirtualBoxGuestProcessOutputOptions]::None,
        [Parameter()][AllowEmptyCollection()][string[]]$Environment = @(),
        [Parameter()][VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]$CreationOptions = [VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]::None,
        [Parameter()][AllowEmptyCollection()][long[]]$CpuAffinity = @()
    )
    process {
        if ($PSCmdlet.ShouldProcess($ExecutablePath, 'Start guest process with extended options')) {
            $Session.StartProcessEx($ExecutablePath, $ArgumentList, $WorkingDirectory, $TimeoutMilliseconds, $OutputOptions, $Environment, $CreationOptions, $CpuAffinity)
        }
    }
}

function Read-VBoxGuestProcessOutput {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxGuestProcessStreamHandle]$Stream,
        [Parameter(Mandatory=$true)][ValidateRange(1,[uint32]::MaxValue)][uint32]$BytesToRead,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { Write-Output -NoEnumerate ($Process.ReadOutput($Stream, $BytesToRead, $TimeoutMilliseconds)) }
}

function Wait-VBoxGuestProcessAny {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][VirtualBox.Runtime.VirtualBoxGuestProcessWaitForFlag[]]$WaitFor,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Process.WaitForAny($WaitFor, $TimeoutMilliseconds) }
}

function Get-VBoxGuestProcessId {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process { $Session.GetProcessIds() }
}

function Get-VBoxGuestProcess {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateRange(1,[uint32]::MaxValue)][uint32]$ProcessId
    )
    process { $Session.GetProcess($ProcessId) }
}

function Get-VBoxGuestProcessInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process)
    process {
        [pscustomobject]@{
            ProcessId = $Process.ProcessId
            Name = $Process.Name
            ExecutablePath = $Process.ExecutablePath
            Arguments = @($Process.Arguments)
            Environment = @($Process.Environment)
            Status = $Process.Status
        }
    }
}

function Write-VBoxGuestProcessInput {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][byte[]]$Data,
        [Parameter()][switch]$EndOfFile,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000,
        [Parameter()][ValidateRange(1,[uint32]::MaxValue)][uint32]$BufferSize = 65536
    )
    process {
        if ($PSCmdlet.ShouldProcess("guest process $($Process.ProcessId)", 'Write standard input')) {
            $Process.WriteInput($Data, $EndOfFile.IsPresent, $TimeoutMilliseconds, $BufferSize)
        }
    }
}

function Get-VBoxGuestFreeSpace {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.GetFreeSpace($Path) }
}

function Get-VBoxGuestFileSize {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.GetFileSize($Path) }
}

function Set-VBoxGuestFileSize {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Size
    )
    process {
        if ($PSCmdlet.ShouldProcess($Path, "Set guest file size to $Size bytes")) {
            $Session.SetFileSize($Path, $Size)
            $Session.GetFileSize($Path)
        }
    }
}

function Read-VBoxGuestFileAt {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Offset,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][uint32]$Count,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Session.ReadFileAt($Path, $Offset, $Count, $TimeoutMilliseconds) }
}

function Write-VBoxGuestFileAt {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Offset,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][byte[]]$Contents,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process {
        if ($PSCmdlet.ShouldProcess($Path, "Write $($Contents.Length) bytes at offset $Offset")) {
            $Session.WriteFileAt($Path, $Offset, $Contents, $TimeoutMilliseconds)
        }
    }
}

function Open-VBoxGuestDirectory {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [AllowEmptyString()][string]$Filter = '*'
    )
    process { $Session.OpenDirectory($Path, $Filter) }
}

function Read-VBoxGuestDirectory {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectory]$Directory,
        [ValidateRange(0,2147483647)][uint32]$Count = 1
    )
    process { $Directory.Read($Count) }
}

function Reset-VBoxGuestDirectory {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectory]$Directory)
    process { $Directory.Rewind() }
}

function Close-VBoxGuestDirectory {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectory]$Directory)
    process { $Directory.Dispose() }
}

function Open-VBoxGuestFile {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [VirtualBox.Runtime.VirtualBoxGuestFileAccessMode]$AccessMode = [VirtualBox.Runtime.VirtualBoxGuestFileAccessMode]::ReadWrite,
        [VirtualBox.Runtime.VirtualBoxGuestFileOpenAction]$OpenAction = [VirtualBox.Runtime.VirtualBoxGuestFileOpenAction]::OpenExisting,
        [uint32]$CreationMode = 0
    )
    process { $Session.OpenFile($Path, $AccessMode, $OpenAction, $CreationMode) }
}

function Open-VBoxGuestFileEx {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [VirtualBox.Runtime.VirtualBoxGuestFileAccessMode]$AccessMode = [VirtualBox.Runtime.VirtualBoxGuestFileAccessMode]::ReadWrite,
        [VirtualBox.Runtime.VirtualBoxGuestFileOpenAction]$OpenAction = [VirtualBox.Runtime.VirtualBoxGuestFileOpenAction]::OpenExisting,
        [VirtualBox.Runtime.VirtualBoxGuestFileSharingMode]$SharingMode = [VirtualBox.Runtime.VirtualBoxGuestFileSharingMode]::All,
        [uint32]$CreationMode = 0
    )
    process { $Session.OpenFileEx($Path, $AccessMode, $OpenAction, $SharingMode, $CreationMode) }
}

function New-VBoxGuestTemporaryFile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$TemplateName,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [uint32]$Mode = 384,
        [bool]$Secure = $true
    )
    process {
        if ($PSCmdlet.ShouldProcess($Path, "Create guest temporary file from template '$TemplateName'")) {
            $Session.CreateTemporaryFile($TemplateName, $Path, $Mode, $Secure)
        }
    }
}

function Register-VBoxGuestFileEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [VirtualBox.Runtime.VirtualBoxGuestFileEventType[]]$EventType
    )
    process {
        if ($null -eq $EventType -or $EventType.Count -eq 0) { $File.SubscribeEvents() }
        else { $File.SubscribeEvents($EventType) }
    }
}

function Wait-VBoxGuestFileEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFileEventSubscription]$Subscription,
        [ValidateRange(0,2147483647)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Subscription.WaitForEvent($TimeoutMilliseconds) }
}

function Unregister-VBoxGuestFileEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFileEventSubscription]$Subscription
    )
    process { $Subscription.Dispose() }
}

function Read-VBoxGuestFileHandle {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][uint32]$Count,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $File.Read($Count, $TimeoutMilliseconds) }
}

function Read-VBoxGuestFileHandleAt {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Offset,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][uint32]$Count,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $File.ReadAt($Offset, $Count, $TimeoutMilliseconds) }
}

function Write-VBoxGuestFileHandleAt {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Offset,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][byte[]]$Contents,
        [ValidateRange(1,2147483647)][uint32]$BufferSize = 65536,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process { if ($PSCmdlet.ShouldProcess('guest file handle', "Write $($Contents.Length) bytes at offset $Offset")) { $File.WriteAt($Offset, $Contents, $TimeoutMilliseconds, $BufferSize) } }
}

function Write-VBoxGuestFileHandle {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][byte[]]$Contents,
        [ValidateRange(1,2147483647)][uint32]$BufferSize = 65536,
        [ValidateRange(0,4294967295)][uint32]$TimeoutMilliseconds = 30000
    )
    process { if ($PSCmdlet.ShouldProcess('guest file handle', "Write $($Contents.Length) bytes")) { $File.Write($Contents, $TimeoutMilliseconds, $BufferSize) } }
}

function Seek-VBoxGuestFileHandle {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][long]$Offset,
        [VirtualBox.Runtime.VirtualBoxGuestFileSeekOrigin]$Origin = [VirtualBox.Runtime.VirtualBoxGuestFileSeekOrigin]::Begin
    )
    process { $File.Seek($Offset, $Origin) }
}

function Get-VBoxGuestFileHandleLength {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File)
    process { $File.GetSize() }
}

function Set-VBoxGuestFileHandleLength {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][ValidateRange(0,[long]::MaxValue)][long]$Size
    )
    process { if ($PSCmdlet.ShouldProcess('guest file handle', "Set length to $Size bytes")) { $File.SetSize($Size) } }
}

function Close-VBoxGuestFileHandle {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File)
    process { $File.Dispose() }
}

function Get-VBoxGuestFileHandleInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File)
    process { $File.GetInformation() }
}

function Get-VBoxGuestFileHandleObjectInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File)
    process { $File.QueryInfo() }
}

function Set-VBoxGuestFileAcl {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestFile]$File,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Acl,
        [Parameter(Mandatory=$true)][uint32]$Mode
    )
    process { if ($PSCmdlet.ShouldProcess('guest file handle', 'Set guest ACL')) { $File.SetAcl($Acl, $Mode) } }
}

function Test-VBoxGuestFile {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.FileExists($Path) }
}

function Test-VBoxGuestDirectory {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process { $Session.DirectoryExists($Path) }
}

function Get-VBoxGuestSessionInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process { $Session.GetInformation() }
}

function Wait-VBoxGuestSessionAny {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][VirtualBox.Runtime.VirtualBoxGuestSessionWaitForFlag[]]$WaitFor,
        [Parameter()][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Session.WaitForAny($WaitFor, $TimeoutMilliseconds) }
}

function Get-VBoxGuestSessionInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process {
        [pscustomobject]@{
            Id = $Session.Id
            ProtocolVersion = $Session.ProtocolVersion
            Information = $Session.Information
        }
    }
}

function Get-VBoxGuestSessionEnvironment {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process {
        [pscustomobject]@{
            BaseEnvironment = @($Session.EnvironmentBase)
            EnvironmentChanges = @($Session.EnvironmentChanges)
        }
    }
}

function Set-VBoxGuestSessionEnvironmentChanges {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][AllowEmptyCollection()][string[]]$Changes
    )
    process {
        if ($PSCmdlet.ShouldProcess('guest session environment', 'Replace scheduled environment changes')) {
            $Session.EnvironmentChanges = $Changes
            $Session.EnvironmentChanges
        }
    }
}

function Get-VBoxGuestSessionPath {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process {
        $mountPoints = @()
        $mountPointsSupported = $true
        try { $mountPoints = @($Session.MountPoints) }
        catch [System.NotSupportedException] { $mountPointsSupported = $false }
        [pscustomobject]@{
            CurrentDirectory = $Session.CurrentDirectory
            UserHome = $Session.UserHome
            UserDocuments = $Session.UserDocuments
            PathStyle = $Session.PathStyle.ToString()
            MountPoints = $mountPoints
            MountPointsSupported = $mountPointsSupported
        }
    }
}

function Set-VBoxGuestSessionCurrentDirectory {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path
    )
    process {
        if ($PSCmdlet.ShouldProcess($Session.CurrentDirectory, "Set guest current directory to '$Path'")) {
            $Session.CurrentDirectory = $Path
            $Session.CurrentDirectory
        }
    }
}

function Close-VBoxGuestSession {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process { $Session.Dispose() }
}

function Open-VBoxMachineSession {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.OpenSession() }
}

function Get-VBoxGuestInformation {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachineSession]$Session)
    process { $Session.GetGuestInformation() }
}

function Close-VBoxMachineSession {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachineSession]$Session)
    process { $Session.Dispose() }
}

function Get-VBoxMachineFirmwareConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetFirmwareConfiguration() }
}

function Set-VBoxMachineFirmwareConfiguration {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter()][Nullable[bool]]$ACPIEnabled,
        [Parameter()][Nullable[bool]]$IOAPICEnabled,
        [Parameter()][string]$BootMenuMode,
        [Parameter()][string]$FirmwareType,
        [Parameter()][string]$APICMode,
        [Parameter()][Nullable[int64]]$TimeOffset,
        [Parameter()][Nullable[bool]]$PXEDebugEnabled
    )
    process {
        $settings=@('ACPIEnabled','IOAPICEnabled','BootMenuMode','FirmwareType','APICMode','TimeOffset','PXEDebugEnabled')
        if(-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one firmware setting to update.' }
        if($PSCmdlet.ShouldProcess($Machine.Name,'Update firmware configuration')) {
            $Machine.SetFirmwareConfiguration($ACPIEnabled,$IOAPICEnabled,$BootMenuMode,$FirmwareType,$APICMode,$TimeOffset,$PXEDebugEnabled)
            Get-VBoxMachineFirmwareConfiguration -Machine $Machine
        }
    }
}

function Get-VBoxMachineBootOrder {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
          [Parameter(Mandatory=$true)][ValidateRange(1,4294967295)][uint32]$Position)
    process { [pscustomobject]@{Position=$Position;Device=$Machine.GetBootOrderDevice($Position)} }
}

function Set-VBoxMachineBootOrder {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
          [Parameter(Mandatory=$true)][ValidateRange(1,4294967295)][uint32]$Position,
          [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Device)
    process { if($PSCmdlet.ShouldProcess("$($Machine.Name) boot position $Position","Set boot device to $Device")) { $Machine.SetBootOrderDevice($Position,$Device); Get-VBoxMachineBootOrder -Machine $Machine -Position $Position } }
}

function Get-VBoxMachineParallelPort {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
          [Parameter(Mandatory=$true)][uint32]$Slot)
    process { $Machine.GetParallelPortConfiguration($Slot) }
}

function Set-VBoxMachineParallelPort {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][Nullable[uint32]]$IOBase,
        [Parameter()][Nullable[uint32]]$IRQ,
        [Parameter()][AllowEmptyString()][string]$Path
    )
    process {
        $settings=@('Enabled','IOBase','IRQ','Path')
        if(-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one parallel port setting to update.' }
        if($PSCmdlet.ShouldProcess("$($Machine.Name) parallel port $Slot",'Update parallel port configuration')) {
            $Machine.SetParallelPortConfiguration($Slot,$Enabled,$IOBase,$IRQ,$Path)
            Get-VBoxMachineParallelPort -Machine $Machine -Slot $Slot
        }
    }
}

function Get-VBoxMachineSerialPort {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
          [Parameter(Mandatory=$true)][uint32]$Slot)
    process { $Machine.GetSerialPortConfiguration($Slot) }
}

function Set-VBoxMachineSerialPort {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][Nullable[uint32]]$IOAddress,
        [Parameter()][Nullable[uint32]]$IRQ,
        [Parameter()][string]$HostMode,
        [Parameter()][Nullable[bool]]$Server,
        [Parameter()][AllowEmptyString()][string]$Path,
        [Parameter()][string]$UartType
    )
    process {
        $settings=@('Enabled','IOAddress','IRQ','HostMode','Server','Path','UartType')
        if(-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one serial port setting to update.' }
        if($PSCmdlet.ShouldProcess("$($Machine.Name) serial port $Slot",'Update serial port configuration')) {
            $Machine.SetSerialPortConfiguration($Slot,$Enabled,$IOAddress,$IRQ,$HostMode,$Server,$Path,$UartType)
            Get-VBoxMachineSerialPort -Machine $Machine -Slot $Slot
        }
    }
}

function Get-VBoxMachineAudioConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetAudioConfiguration() }
}

function Set-VBoxMachineAudioConfiguration {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][Nullable[bool]]$EnabledIn,
        [Parameter()][Nullable[bool]]$EnabledOut,
        [Parameter()][ValidateNotNullOrEmpty()][string]$AudioController,
        [Parameter()][ValidateNotNullOrEmpty()][string]$AudioCodec,
        [Parameter()][ValidateNotNullOrEmpty()][string]$AudioDriver
    )
    process {
        $settings=@('Enabled','EnabledIn','EnabledOut','AudioController','AudioCodec','AudioDriver')
        if(-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one audio setting to update.' }
        if($PSCmdlet.ShouldProcess($Machine.Name,'Update machine audio configuration')) {
            $Machine.SetAudioConfiguration($Enabled,$EnabledIn,$EnabledOut,$AudioController,$AudioCodec,$AudioDriver)
            Get-VBoxMachineAudioConfiguration -Machine $Machine
        }
    }
}

function Get-VBoxMachineGraphicsConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true, ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetGraphicsConfiguration() }
}

function Set-VBoxMachineGraphicsConfiguration {
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true, ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter()][ValidateRange(1,4294967295)][Nullable[uint32]]$VRAMSize,
        [Parameter()][ValidateRange(1,4294967295)][Nullable[uint32]]$MonitorCount
    )
    process {
        if (-not $PSBoundParameters.ContainsKey('VRAMSize') -and -not $PSBoundParameters.ContainsKey('MonitorCount')) { throw 'Specify VRAMSize, MonitorCount, or both.' }
        if ($PSCmdlet.ShouldProcess($Machine.Name, 'Update graphics configuration')) {
            if ($PSBoundParameters.ContainsKey('VRAMSize')) { $Machine.SetVRAMSize($VRAMSize.Value) }
            if ($PSBoundParameters.ContainsKey('MonitorCount')) { $Machine.SetMonitorCount($MonitorCount.Value) }
            Get-VBoxMachineGraphicsConfiguration -Machine $Machine
        }
    }
}

function Get-VBoxMachinePerformanceConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true, ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process { $Machine.GetPerformanceConfiguration() }
}

function Set-VBoxMachinePerformanceConfiguration {
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true, ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter()][Nullable[bool]]$CPUHotPlugEnabled,
        [Parameter()][ValidateRange(1,100)][Nullable[uint32]]$CPUExecutionCap,
        [Parameter()][Nullable[uint32]]$MemoryBalloonSize,
        [Parameter()][Nullable[bool]]$PageFusionEnabled,
        [Parameter()][Nullable[bool]]$IOCacheEnabled,
        [Parameter()][Nullable[uint32]]$IOCacheSize
    )
    process {
        $settings = @('CPUHotPlugEnabled','CPUExecutionCap','MemoryBalloonSize','PageFusionEnabled','IOCacheEnabled','IOCacheSize')
        if (-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one machine performance setting to update.' }
        if ($PSCmdlet.ShouldProcess($Machine.Name, 'Update machine performance settings')) {
            if ($PSBoundParameters.ContainsKey('CPUHotPlugEnabled')) { $Machine.SetCPUHotPlugEnabled($CPUHotPlugEnabled.Value) }
            if ($PSBoundParameters.ContainsKey('CPUExecutionCap')) { $Machine.SetCPUExecutionCap($CPUExecutionCap.Value) }
            if ($PSBoundParameters.ContainsKey('MemoryBalloonSize')) { $Machine.SetMemoryBalloonSize($MemoryBalloonSize.Value) }
            if ($PSBoundParameters.ContainsKey('PageFusionEnabled')) { $Machine.SetPageFusionEnabled($PageFusionEnabled.Value) }
            if ($PSBoundParameters.ContainsKey('IOCacheEnabled')) { $Machine.SetIOCacheEnabled($IOCacheEnabled.Value) }
            if ($PSBoundParameters.ContainsKey('IOCacheSize')) { $Machine.SetIOCacheSize($IOCacheSize.Value) }
            Get-VBoxMachinePerformanceConfiguration -Machine $Machine
        }
    }
}

function Get-VBoxMachineConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        $configuration = $Machine.GetConfigurationInfo()
        [pscustomobject]@{
            Name = $Machine.Name
            HardwareVersion = $configuration.HardwareVersion
            HardwareUUID = $configuration.HardwareUUID
            MemoryBalloonSizeMB = $configuration.MemoryBalloonSize
            CPUHotPlugEnabled = $configuration.CPUHotPlugEnabled
            PageFusionEnabled = $configuration.PageFusionEnabled
            CPUIDPortabilityLevel = $configuration.CPUIDPortabilityLevel
            SnapshotCount = $configuration.SnapshotCount
            LastStateChange = [DateTimeOffset]::FromUnixTimeMilliseconds($configuration.LastStateChange)
            StateFilePath = $configuration.StateFilePath
            LogFolder = $configuration.LogFolder
            Machine = $Machine
        }
    }
}

function Get-VBoxCurrentSnapshot {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        $snapshot = $Machine.GetCurrentSnapshotInfo()
        if ($null -ne $snapshot) {
        [pscustomobject]@{
            MachineName = $Machine.Name
            Id = $snapshot.Id
            Name = $snapshot.Name
            Description = $snapshot.Description
            TimeStamp = [DateTimeOffset]::FromUnixTimeMilliseconds($snapshot.TimeStamp)
            ChildrenCount = $snapshot.ChildrenCount
            IsOnline = $snapshot.IsOnline
            Children = @($snapshot.Children | ForEach-Object {
                [pscustomobject]@{
                    Id = $_.Id
                    Name = $_.Name
                    Description = $_.Description
                    TimeStamp = [DateTimeOffset]::FromUnixTimeMilliseconds($_.TimeStamp)
                    ChildrenCount = $_.ChildrenCount
                    IsOnline = $_.IsOnline
                }
            })
            Machine = $Machine
        }
        }
    }
}

function Get-VBoxSnapshot {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$false)][AllowNull()][string]$NameOrId
    )
    process {
        $snapshot = $Machine.FindSnapshotInfo($NameOrId)
        if ($null -ne $snapshot) {
            [pscustomobject]@{
                MachineName = $Machine.Name
                Id = $snapshot.Id
                Name = $snapshot.Name
                Description = $snapshot.Description
                TimeStamp = [DateTimeOffset]::FromUnixTimeMilliseconds($snapshot.TimeStamp)
                ChildrenCount = $snapshot.ChildrenCount
                IsOnline = $snapshot.IsOnline
                Children = @($snapshot.Children | ForEach-Object {
                    [pscustomobject]@{
                        Id = $_.Id
                        Name = $_.Name
                        Description = $_.Description
                        TimeStamp = [DateTimeOffset]::FromUnixTimeMilliseconds($_.TimeStamp)
                        ChildrenCount = $_.ChildrenCount
                        IsOnline = $_.IsOnline
                    }
                })
                Machine = $Machine
            }
        }
    }
}

function Restore-VBoxSnapshot {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NameOrId
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Restore snapshot '$NameOrId'")) {
            $Machine.RestoreSnapshot($NameOrId)
        }
    }
}

function Get-VBoxHostUsbDevice {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($device in $Connection.GetHostUsbDevices()) {
            [pscustomobject]@{
                Id = $device.Id
                VendorId = $device.VendorId
                ProductId = $device.ProductId
                Revision = $device.Revision
                Manufacturer = $device.Manufacturer
                Product = $device.Product
                SerialNumber = $device.SerialNumber
                Address = $device.Address
                Port = $device.Port
                PortPath = $device.PortPath
                Version = $device.Version
                Speed = $device.Speed
                Remote = $device.Remote
                DeviceInfo = $device.DeviceInfo
                Backend = $device.Backend
                State = $device.State
            }
        }
    }
}


function Add-VBoxHostUsbDeviceSource {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Backend,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Id,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Address,
        [Parameter()][string[]]$PropertyNames = @(),
        [Parameter()][string[]]$PropertyValues = @(),
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess("$Backend/$Id", 'Add USB device source')) {
            $Connection.AddHostUSBDeviceSource($Backend, $Id, $Address, $PropertyNames, $PropertyValues)
        }
    }
}

function Remove-VBoxHostUsbDeviceSource {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Id,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($Id, 'Remove USB device source')) {
            $Connection.RemoveHostUSBDeviceSource($Id)
        }
    }
}

function Set-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][string]$IPAddress,
        [Parameter()][string]$NetworkMask,
        [Parameter()][string]$LowerIP,
        [Parameter()][string]$UpperIP,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        $hasConfiguration = $false
        foreach ($name in @('IPAddress','NetworkMask','LowerIP','UpperIP')) { if ($PSBoundParameters.ContainsKey($name)) { $hasConfiguration = $true } }
        if ($hasConfiguration) {
            foreach ($name in @('IPAddress','NetworkMask','LowerIP','UpperIP')) {
                if (-not $PSBoundParameters.ContainsKey($name) -or [string]::IsNullOrWhiteSpace([string]$PSBoundParameters[$name])) {
                    throw "When changing DHCP configuration, -$name and all other address parameters are required."
                }
            }
        }
        if (-not $PSBoundParameters.ContainsKey('Enabled') -and -not $hasConfiguration) {
            throw 'Specify -Enabled or all four DHCP address parameters.'
        }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Update DHCP server settings')) {
            if ($PSBoundParameters.ContainsKey('Enabled')) { $Connection.SetDhcpServerEnabled($NetworkName, [bool]$Enabled) }
            if ($hasConfiguration) { $Connection.SetDhcpServerConfiguration($NetworkName, $IPAddress, $NetworkMask, $LowerIP, $UpperIP) }
            Get-VBoxDHCPServer -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function New-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Create DHCP server')) {
            $Connection.CreateDhcpServer($NetworkName)
            Get-VBoxDHCPServer -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Remove-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Remove DHCP server')) { $Connection.RemoveDhcpServer($NetworkName) }
    }
}

function Start-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$TrunkName,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$TrunkType,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, "Start DHCP server on trunk '$TrunkName' ($TrunkType)")) {
            $Connection.StartDhcpServer($NetworkName, $TrunkName, $TrunkType)
        }
    }
}

function Stop-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Stop DHCP server')) { $Connection.StopDhcpServer($NetworkName) }
    }
}

function Restart-VBoxDHCPServer {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Restart DHCP server')) { $Connection.RestartDhcpServer($NetworkName) }
    }
}

function New-VBoxNATNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Create NAT network')) {
            $Connection.CreateNatNetwork($NetworkName)
            Get-VBoxNATNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Remove-VBoxNATNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Remove NAT network')) { $Connection.RemoveNatNetwork($NetworkName) }
    }
}

function Set-VBoxNATNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][string]$Network,
        [Parameter()][Nullable[bool]]$IPv6Enabled,
        [Parameter()][string]$IPv6Prefix,
        [Parameter()][Nullable[bool]]$AdvertiseDefaultIPv6RouteEnabled,
        [Parameter()][Nullable[bool]]$NeedDhcpServer,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        $settings = @('Enabled','Network','IPv6Enabled','IPv6Prefix','AdvertiseDefaultIPv6RouteEnabled','NeedDhcpServer')
        if (-not ($settings | Where-Object { $PSBoundParameters.ContainsKey($_) })) { throw 'Specify at least one NAT network setting to update.' }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Update NAT network settings')) {
            $Connection.SetNatNetworkConfiguration($NetworkName, $Enabled, $Network, $IPv6Enabled, $IPv6Prefix, $AdvertiseDefaultIPv6RouteEnabled, $NeedDhcpServer)
            Get-VBoxNATNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Start-VBoxNATNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Start NAT network')) { $Connection.StartNatNetwork($NetworkName) }
    }
}

function Stop-VBoxNATNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Stop NAT network')) { $Connection.StopNatNetwork($NetworkName) }
    }
}

function Get-VBoxNATPortForwardRule {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipelineByPropertyName=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][switch]$IPv6,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($rule in $Connection.GetNatPortForwardRules($NetworkName)) {
            if ($PSBoundParameters.ContainsKey('IPv6') -and [bool]$IPv6 -ne $rule.IPv6) { continue }
            [pscustomobject]@{
                NetworkName = $NetworkName
                Name = $rule.Name
                Protocol = $rule.Protocol.ToString()
                IPv6 = $rule.IPv6
                HostIP = $rule.HostIP
                HostPort = $rule.HostPort
                GuestIP = $rule.GuestIP
                GuestPort = $rule.GuestPort
                RawRule = $rule.RawRule
            }
        }
    }
}

function Add-VBoxNATPortForwardRule {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$RuleName,
        [Parameter(Mandatory=$true)][ValidateSet('UDP','TCP')][string]$Protocol,
        [Parameter(Mandatory=$true)][ValidateRange(0,65535)][uint16]$HostPort,
        [Parameter(Mandatory=$true)][ValidateRange(0,65535)][uint16]$GuestPort,
        [Parameter()][AllowEmptyString()][string]$HostIP = '',
        [Parameter()][AllowEmptyString()][string]$GuestIP = '',
        [Parameter()][switch]$IPv6,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $protocolValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxNatProtocol], $Protocol, $true)
        $family = if ($IPv6) { 'IPv6' } else { 'IPv4' }
        if ($PSCmdlet.ShouldProcess("$NetworkName/$RuleName", "Add $family $Protocol port-forward rule")) {
            $Connection.AddNatPortForwardRule($NetworkName, $RuleName, $protocolValue, [bool]$IPv6, $HostIP, $HostPort, $GuestIP, $GuestPort)
        }
    }
}

function Remove-VBoxNATPortForwardRule {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$RuleName,
        [Parameter()][switch]$IPv6,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $family = if ($IPv6) { 'IPv6' } else { 'IPv4' }
        if ($PSCmdlet.ShouldProcess("$NetworkName/$RuleName", "Remove $family port-forward rule")) {
            $Connection.RemoveNatPortForwardRule($NetworkName, $RuleName, [bool]$IPv6)
        }
    }
}

function Install-VBoxExtensionPack {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path,
        [Parameter()][switch]$Replace,
        [Parameter()][AllowEmptyString()][string]$DisplayInfo = '',
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Extension pack archive '$Path' does not exist or is not a file." }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($Path, 'Install VirtualBox extension pack')) {
            $progress = $Connection.InstallExtensionPack($Path, [bool]$Replace, $DisplayInfo)
            try {
                $progress.WaitForCompletion()
                Get-VBoxExtensionPack -Connection $Connection
            }
            finally { $progress.Dispose() }
        }
    }
}

function Uninstall-VBoxExtensionPack {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter()][switch]$Force,
        [Parameter()][AllowEmptyString()][string]$DisplayInfo = '',
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($Name, 'Uninstall VirtualBox extension pack')) {
            $progress = $Connection.UninstallExtensionPack($Name, [bool]$Force, $DisplayInfo)
            try {
                $progress.WaitForCompletion()
                Get-VBoxExtensionPack -Connection $Connection
            }
            finally { $progress.Dispose() }
        }
    }
}

function New-VBoxCloudProfile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProviderId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][System.Collections.IDictionary]$Properties,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $names = @($Properties.Keys | ForEach-Object { [string]$_ })
        $values = @($names | ForEach-Object { [string]$Properties[$_] })
        if ($PSCmdlet.ShouldProcess("$ProviderId/$Name", 'Create cloud profile')) {
            $Connection.CreateCloudProfile($ProviderId, $Name, [string[]]$names, [string[]]$values)
            Get-VBoxCloudProfile -ProviderId $ProviderId -Connection $Connection
        }
    }
}

function Set-VBoxCloudProfile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProviderId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][System.Collections.IDictionary]$Properties,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($Properties.Count -eq 0) { throw 'At least one cloud profile property is required.' }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $names = @($Properties.Keys | ForEach-Object { [string]$_ })
        $values = @($names | ForEach-Object { [string]$Properties[$_] })
        if ($PSCmdlet.ShouldProcess("$ProviderId/$Name", 'Update cloud profile properties')) {
            $Connection.SetCloudProfileProperties($ProviderId, $Name, [string[]]$names, [string[]]$values)
            Get-VBoxCloudProfile -ProviderId $ProviderId -Connection $Connection
        }
    }
}

function Remove-VBoxCloudProfile {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProviderId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess("$ProviderId/$Name", 'Remove cloud profile')) {
            $Connection.RemoveCloudProfile($ProviderId, $Name)
            Get-VBoxCloudProfile -ProviderId $ProviderId -Connection $Connection
        }
    }
}

function Get-VBoxGlobalExtraData {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $data = $Connection.GetGlobalExtraData()
        foreach ($key in $data.Keys) { [pscustomobject]@{ Key = $key; Value = $data[$key] } }
    }
}

function Set-VBoxGlobalExtraData {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Key,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($Key, 'Set global VirtualBox extra data')) {
            $Connection.SetGlobalExtraData($Key, $Value)
            Get-VBoxGlobalExtraData -Connection $Connection | Where-Object { $_.Key -eq $Key }
        }
    }
}

function Get-VBoxMachineExtraData {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Machine,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $data = $Connection.GetMachineExtraData($Machine)
        foreach ($key in $data.Keys) { [pscustomobject]@{ Machine = $Machine; Key = $key; Value = $data[$key] } }
    }
}

function Set-VBoxMachineExtraData {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Key,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess("$Machine/$Key", 'Set machine VirtualBox extra data')) {
            $Connection.SetMachineExtraData($Machine, $Key, $Value)
            Get-VBoxMachineExtraData -Machine $Machine -Connection $Connection | Where-Object { $_.Key -eq $Key }
        }
    }
}

function Get-VBoxCloudProfileProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProviderId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProfileName,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $properties = $Connection.GetCloudProfileProperties($ProviderId, $ProfileName)
        foreach ($name in $properties.Keys) {
            [pscustomobject]@{ ProviderId = $ProviderId; ProfileName = $ProfileName; Name = $name; Value = $properties[$name] }
        }
    }
}

function Get-VBoxCloudProfile {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ProviderId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($profile in $Connection.GetCloudProfiles($ProviderId)) {
            [pscustomobject]@{ Name = $profile.Name; ProviderId = $profile.ProviderId }
        }
    }
}

function Get-VBoxCloudProvider {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($provider in $Connection.GetCloudProviders()) {
            [pscustomobject]@{
                Id = $provider.Id
                Name = $provider.Name
                ShortName = $provider.ShortName
                ProfileNames = @($provider.ProfileNames)
                SupportedPropertyNames = @($provider.SupportedPropertyNames)
            }
        }
    }
}

function Get-VBoxCloudNetwork {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($network in $Connection.GetCloudNetworks()) {
            [pscustomobject]@{ NetworkName = $network.NetworkName; Enabled = $network.Enabled; Provider = $network.Provider; Profile = $network.Profile; NetworkId = $network.NetworkId }
        }
    }
}

function New-VBoxCloudNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Create cloud network')) {
            $Connection.CreateCloudNetwork($NetworkName)
            Get-VBoxCloudNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Remove-VBoxCloudNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Remove cloud network')) { $Connection.RemoveCloudNetwork($NetworkName) }
    }
}

function Set-VBoxCloudNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][string]$Provider,
        [Parameter()][string]$Profile,
        [Parameter()][string]$NetworkId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if (-not ($PSBoundParameters.ContainsKey('Enabled') -or $PSBoundParameters.ContainsKey('Provider') -or $PSBoundParameters.ContainsKey('Profile') -or $PSBoundParameters.ContainsKey('NetworkId'))) { throw 'Specify at least one cloud network setting to update.' }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Update cloud network settings')) {
            $Connection.SetCloudNetworkConfiguration($NetworkName, $Enabled, $Provider, $Profile, $NetworkId)
            Get-VBoxCloudNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Get-VBoxHostOnlyNetwork {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($network in $Connection.GetHostOnlyNetworks()) {
            [pscustomobject]@{ NetworkName = $network.NetworkName; Enabled = $network.Enabled; NetworkMask = $network.NetworkMask }
        }
    }
}

function New-VBoxHostOnlyNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Create host-only network')) {
            $Connection.CreateHostOnlyNetwork($NetworkName)
            Get-VBoxHostOnlyNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Remove-VBoxHostOnlyNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
          [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Remove host-only network')) { $Connection.RemoveHostOnlyNetwork($NetworkName) }
    }
}

function Set-VBoxHostOnlyNetwork {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkName,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][string]$NetworkMask,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if (-not ($PSBoundParameters.ContainsKey('Enabled') -or $PSBoundParameters.ContainsKey('NetworkMask'))) { throw 'Specify -Enabled or -NetworkMask.' }
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($NetworkName, 'Update host-only network settings')) {
            $Connection.SetHostOnlyNetworkConfiguration($NetworkName, $Enabled, $NetworkMask)
            Get-VBoxHostOnlyNetwork -Connection $Connection | Where-Object { $_.NetworkName -eq $NetworkName }
        }
    }
}

function Get-VBoxExtensionPack {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($pack in $Connection.GetExtensionPacks()) {
            [pscustomobject]@{
                Name = $pack.Name
                Description = $pack.Description
                Version = $pack.Version
                Revision = $pack.Revision
                Edition = $pack.Edition
                Usable = $pack.Usable
                WhyUnusable = $pack.WhyUnusable
            }
        }
    }
}

function Get-VBoxNATNetwork {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($network in $Connection.GetNatNetworks()) {
            [pscustomobject]@{
                NetworkName = $network.NetworkName
                Enabled = $network.Enabled
                Network = $network.Network
                Gateway = $network.Gateway
                IPv6Enabled = $network.IPv6Enabled
                IPv6Prefix = $network.IPv6Prefix
                AdvertiseDefaultIPv6RouteEnabled = $network.AdvertiseDefaultIPv6RouteEnabled
            }
        }
    }
}

function Get-VBoxDHCPServer {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($server in $Connection.GetDhcpServers()) {
            [pscustomobject]@{
                NetworkName = $server.NetworkName
                Enabled = $server.Enabled
                IPAddress = $server.IPAddress
                NetworkMask = $server.NetworkMask
                LowerIP = $server.LowerIP
                UpperIP = $server.UpperIP
            }
        }
    }
}

function Set-VBoxHostOnlyNetworkInterfaceIPv4 {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$InterfaceId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$IPAddress,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$NetworkMask,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($InterfaceId, "Set static IPv4 address $IPAddress/$NetworkMask on host-only interface")) {
            $Connection.SetHostOnlyNetworkInterfaceIPv4($InterfaceId, $IPAddress, $NetworkMask)
        }
    }
}

function Set-VBoxHostOnlyNetworkInterfaceIPv6 {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$InterfaceId,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$IPAddress,
        [Parameter(Mandatory=$true)][ValidateRange(0,128)][uint32]$NetworkPrefixLength,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($InterfaceId, "Set static IPv6 address $IPAddress/$NetworkPrefixLength on host-only interface")) {
            $Connection.SetHostOnlyNetworkInterfaceIPv6($InterfaceId, $IPAddress, $NetworkPrefixLength)
        }
    }
}

function Enable-VBoxHostOnlyNetworkInterfaceDHCP {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$InterfaceId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($InterfaceId, 'Enable DHCP on host-only interface')) {
            $Connection.EnableHostOnlyNetworkInterfaceDHCP($InterfaceId)
        }
    }
}

function Invoke-VBoxHostOnlyNetworkInterfaceDHCPRediscovery {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$InterfaceId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($InterfaceId, 'Request DHCP rediscovery on host-only interface')) {
            $Connection.RediscoverHostOnlyNetworkInterfaceDHCP($InterfaceId)
        }
    }
}

function New-VBoxHostOnlyNetworkInterface {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess('VirtualBox host', 'Create host-only network interface')) {
            $Connection.CreateHostOnlyNetworkInterface()
        }
    }
}

function Remove-VBoxHostOnlyNetworkInterface {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$InterfaceId,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        if ($PSCmdlet.ShouldProcess($InterfaceId, 'Remove host-only network interface')) {
            $Connection.RemoveHostOnlyNetworkInterface($InterfaceId)
        }
    }
}

function Get-VBoxHostNetworkInterface {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($networkInterface in $Connection.GetHostNetworkInterfaces()) {
            [pscustomobject]@{
                Name = $networkInterface.Name
                ShortName = $networkInterface.ShortName
                Id = $networkInterface.Id
                NetworkName = $networkInterface.NetworkName
                DHCPEnabled = $networkInterface.DHCPEnabled
                IPAddress = $networkInterface.IPAddress
                NetworkMask = $networkInterface.NetworkMask
                IPv6Supported = $networkInterface.IPv6Supported
                IPv6Address = $networkInterface.IPv6Address
                IPv6NetworkMaskPrefixLength = $networkInterface.IPv6NetworkMaskPrefixLength
                HardwareAddress = $networkInterface.HardwareAddress
                MediumType = $networkInterface.MediumType
                Status = $networkInterface.Status
                InterfaceType = $networkInterface.InterfaceType
                Wireless = $networkInterface.Wireless
            }
        }
    }
}

function Get-VBoxMachineUsbDeviceFilter {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        foreach ($filter in $Machine.GetUsbDeviceFilters()) {
            [pscustomobject]@{
                MachineName = $Machine.Name
                Name = $filter.Name
                Active = $filter.Active
                VendorId = $filter.VendorId
                ProductId = $filter.ProductId
                Revision = $filter.Revision
                Manufacturer = $filter.Manufacturer
                Product = $filter.Product
                SerialNumber = $filter.SerialNumber
                Port = $filter.Port
                Remote = $filter.Remote
                MaskedInterfaces = $filter.MaskedInterfaces
                Machine = $Machine
            }
        }
    }
}

function Add-VBoxMachineUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][uint32]$Position,
        [bool]$Active = $true,
        [Parameter()][AllowNull()][string]$VendorId,
        [Parameter()][AllowNull()][string]$ProductId,
        [Parameter()][AllowNull()][string]$Revision,
        [Parameter()][AllowNull()][string]$Manufacturer,
        [Parameter()][AllowNull()][string]$Product,
        [Parameter()][AllowNull()][string]$SerialNumber,
        [Parameter()][AllowNull()][string]$Port,
        [Parameter()][AllowNull()][string]$Remote,
        [uint32]$MaskedInterfaces = 0
    )
    process {
        if ($PSCmdlet.ShouldProcess('VirtualBox machine', "Add USB device filter '$Name' at position $Position")) {
            if ($null -eq $Machine) { throw 'A VirtualBoxMachine object is required to add a machine USB filter.' }
            $options = [VirtualBox.Runtime.VirtualBoxMachineUsbDeviceFilterOptions]::new()
            $options.Name = $Name
            $options.Active = $Active
            $options.VendorId = $VendorId
            $options.ProductId = $ProductId
            $options.Revision = $Revision
            $options.Manufacturer = $Manufacturer
            $options.Product = $Product
            $options.SerialNumber = $SerialNumber
            $options.Port = $Port
            $options.Remote = $Remote
            $options.MaskedInterfaces = $MaskedInterfaces
            $Machine.AddUsbDeviceFilter($options, $Position)
            Get-VBoxMachineUsbDeviceFilter -Machine $Machine
        }
    }
}

function Set-VBoxMachineUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Position,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [bool]$Active = $true,
        [Parameter()][AllowNull()][string]$VendorId,
        [Parameter()][AllowNull()][string]$ProductId,
        [Parameter()][AllowNull()][string]$Revision,
        [Parameter()][AllowNull()][string]$Manufacturer,
        [Parameter()][AllowNull()][string]$Product,
        [Parameter()][AllowNull()][string]$SerialNumber,
        [Parameter()][AllowNull()][string]$Port,
        [Parameter()][AllowNull()][string]$Remote,
        [uint32]$MaskedInterfaces = 0
    )
    process {
        if ($PSCmdlet.ShouldProcess("VirtualBox machine USB filter at position $Position", "Update filter '$Name'")) {
            if ($null -eq $Machine) { throw 'A VirtualBoxMachine object is required to update a machine USB filter.' }
            $options = [VirtualBox.Runtime.VirtualBoxMachineUsbDeviceFilterOptions]::new()
            $options.Name = $Name
            $options.Active = $Active
            $options.VendorId = $VendorId
            $options.ProductId = $ProductId
            $options.Revision = $Revision
            $options.Manufacturer = $Manufacturer
            $options.Product = $Product
            $options.SerialNumber = $SerialNumber
            $options.Port = $Port
            $options.Remote = $Remote
            $options.MaskedInterfaces = $MaskedInterfaces
            $Machine.UpdateUsbDeviceFilter($Position, $options)
            Get-VBoxMachineUsbDeviceFilter -Machine $Machine
        }
    }
}

function Remove-VBoxMachineUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Position
    )
    process {
        if ($PSCmdlet.ShouldProcess('VirtualBox machine', "Remove USB device filter at position $Position")) {
            if ($null -eq $Machine) { throw 'A VirtualBoxMachine object is required to remove a machine USB filter.' }
            $Machine.RemoveUsbDeviceFilter($Position)
            Get-VBoxMachineUsbDeviceFilter -Machine $Machine
        }
    }
}

function Get-VBoxHostUsbDeviceFilter {
    [CmdletBinding()]
    param([Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection)
    process {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        foreach ($filter in $Connection.GetHostUsbDeviceFilters()) {
            [pscustomobject]@{
                Name = $filter.Name
                Active = $filter.Active
                VendorId = $filter.VendorId
                Action = $filter.Action
                ProductId = $filter.ProductId
                Revision = $filter.Revision
                Manufacturer = $filter.Manufacturer
                Product = $filter.Product
                SerialNumber = $filter.SerialNumber
                Port = $filter.Port
                Remote = $filter.Remote
                MaskedInterfaces = $filter.MaskedInterfaces
            }
        }
    }
}

function Add-VBoxHostUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][uint32]$Position,
        [bool]$Active = $true,
        [Parameter()][ValidateSet('Ignore','Hold')][string]$Action = 'Hold',
        [Parameter()][AllowNull()][string]$VendorId,
        [Parameter()][AllowNull()][string]$ProductId,
        [Parameter()][AllowNull()][string]$Revision,
        [Parameter()][AllowNull()][string]$Manufacturer,
        [Parameter()][AllowNull()][string]$Product,
        [Parameter()][AllowNull()][string]$SerialNumber,
        [Parameter()][AllowNull()][string]$Port,
        [Parameter()][AllowNull()][string]$Remote,
        [uint32]$MaskedInterfaces = 0
    )
    process {
        if ($PSCmdlet.ShouldProcess('VirtualBox host', "Add USB device filter '$Name' at position $Position")) {
            if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
            $options = [VirtualBox.Runtime.VirtualBoxUsbDeviceFilterOptions]::new()
            $options.Name = $Name
            $options.Active = $Active
            $options.Action = [VirtualBox.Runtime.VirtualBoxUsbDeviceFilterAction][System.Enum]::Parse([VirtualBox.Runtime.VirtualBoxUsbDeviceFilterAction], $Action)
            $options.VendorId = $VendorId
            $options.ProductId = $ProductId
            $options.Revision = $Revision
            $options.Manufacturer = $Manufacturer
            $options.Product = $Product
            $options.SerialNumber = $SerialNumber
            $options.Port = $Port
            $options.Remote = $Remote
            $options.MaskedInterfaces = $MaskedInterfaces
            $Connection.AddHostUsbDeviceFilter($options, $Position)
            Get-VBoxHostUsbDeviceFilter -Connection $Connection
        }
    }
}

function Set-VBoxHostUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter(Mandatory=$true)][uint32]$Position,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [bool]$Active = $true,
        [Parameter()][ValidateSet('Ignore','Hold')][string]$Action = 'Hold',
        [Parameter()][AllowNull()][string]$VendorId,
        [Parameter()][AllowNull()][string]$ProductId,
        [Parameter()][AllowNull()][string]$Revision,
        [Parameter()][AllowNull()][string]$Manufacturer,
        [Parameter()][AllowNull()][string]$Product,
        [Parameter()][AllowNull()][string]$SerialNumber,
        [Parameter()][AllowNull()][string]$Port,
        [Parameter()][AllowNull()][string]$Remote,
        [uint32]$MaskedInterfaces = 0
    )
    process {
        if ($PSCmdlet.ShouldProcess("VirtualBox host USB filter at position $Position", "Update filter '$Name'")) {
            if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
            $options = [VirtualBox.Runtime.VirtualBoxUsbDeviceFilterOptions]::new()
            $options.Name = $Name
            $options.Active = $Active
            $options.Action = [VirtualBox.Runtime.VirtualBoxUsbDeviceFilterAction][System.Enum]::Parse([VirtualBox.Runtime.VirtualBoxUsbDeviceFilterAction], $Action)
            $options.VendorId = $VendorId
            $options.ProductId = $ProductId
            $options.Revision = $Revision
            $options.Manufacturer = $Manufacturer
            $options.Product = $Product
            $options.SerialNumber = $SerialNumber
            $options.Port = $Port
            $options.Remote = $Remote
            $options.MaskedInterfaces = $MaskedInterfaces
            $Connection.UpdateHostUsbDeviceFilter($Position, $options)
            Get-VBoxHostUsbDeviceFilter -Connection $Connection
        }
    }
}

function Remove-VBoxHostUsbDeviceFilter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection,
        [Parameter(Mandatory=$true)][uint32]$Position
    )
    process {
        if ($PSCmdlet.ShouldProcess('VirtualBox host', "Remove USB device filter at position $Position")) {
            if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
            $Connection.RemoveHostUsbDeviceFilter($Position)
            Get-VBoxHostUsbDeviceFilter -Connection $Connection
        }
    }
}

function Get-VBoxMachineNetworkAdapter {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot
    )
    process {
        $adapter = $Machine.GetNetworkAdapter($Slot)
        [pscustomobject]@{
            MachineName = $Machine.Name
            AdapterType = $adapter.AdapterType
            Slot = $adapter.Slot
            Enabled = $adapter.Enabled
            MACAddress = $adapter.MACAddress
            AttachmentType = $adapter.AttachmentType
            BridgedInterface = $adapter.BridgedInterface
            HostOnlyInterface = $adapter.HostOnlyInterface
            InternalNetwork = $adapter.InternalNetwork
            NATNetwork = $adapter.NATNetwork
            GenericDriver = $adapter.GenericDriver
            CableConnected = $adapter.CableConnected
            PromiscuousModePolicy = $adapter.PromiscuousModePolicy
            TraceEnabled = $adapter.TraceEnabled
            TraceFile = $adapter.TraceFile
            BootPriority = $adapter.BootPriority
            BandwidthGroup = $adapter.BandwidthGroup
            CloudNetwork = $adapter.CloudNetwork
            HostOnlyNetwork = $adapter.HostOnlyNetwork
            LineSpeed = $adapter.LineSpeed
            Machine = $Machine
        }
    }
}

function Set-VBoxMachineNetworkAdapter {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter()][ValidateNotNullOrEmpty()][string]$AdapterType,
        [Parameter()][Nullable[bool]]$Enabled,
        [Parameter()][string]$MACAddress,
        [Parameter()][ValidateNotNullOrEmpty()][string]$AttachmentType,
        [Parameter()][AllowEmptyString()][string]$BridgedInterface,
        [Parameter()][AllowEmptyString()][string]$HostOnlyInterface,
        [Parameter()][AllowEmptyString()][string]$InternalNetwork,
        [Parameter()][AllowEmptyString()][string]$NATNetwork,
        [Parameter()][AllowEmptyString()][string]$GenericDriver,
        [Parameter()][Nullable[bool]]$CableConnected,
        [Parameter()][ValidateSet('Deny','AllowNetwork','AllowAll')][string]$PromiscuousModePolicy,
        [Parameter()][Nullable[bool]]$TraceEnabled,
        [Parameter()][AllowEmptyString()][string]$TraceFile,
        [Parameter()][Nullable[uint32]]$BootPriority,
        [Parameter()][AllowEmptyString()][string]$BandwidthGroup,
        [Parameter()][AllowEmptyString()][string]$CloudNetwork,
        [Parameter()][AllowEmptyString()][string]$HostOnlyNetwork,
        [Parameter()][Nullable[uint32]]$LineSpeed,
        [Parameter()][System.Collections.IDictionary]$Properties
    )
    process {
        $configuration = [VirtualBox.Runtime.VirtualBoxNetworkAdapterConfiguration]::new()
        if ($PSBoundParameters.ContainsKey('AdapterType')) { $configuration.AdapterType = $AdapterType }
        if ($PSBoundParameters.ContainsKey('Enabled')) { $configuration.Enabled = $Enabled }
        if ($PSBoundParameters.ContainsKey('MACAddress')) { $configuration.MACAddress = $MACAddress }
        if ($PSBoundParameters.ContainsKey('AttachmentType')) { $configuration.AttachmentType = $AttachmentType }
        if ($PSBoundParameters.ContainsKey('BridgedInterface')) { $configuration.BridgedInterface = $BridgedInterface }
        if ($PSBoundParameters.ContainsKey('HostOnlyInterface')) { $configuration.HostOnlyInterface = $HostOnlyInterface }
        if ($PSBoundParameters.ContainsKey('InternalNetwork')) { $configuration.InternalNetwork = $InternalNetwork }
        if ($PSBoundParameters.ContainsKey('NATNetwork')) { $configuration.NATNetwork = $NATNetwork }
        if ($PSBoundParameters.ContainsKey('GenericDriver')) { $configuration.GenericDriver = $GenericDriver }
        if ($PSBoundParameters.ContainsKey('CableConnected')) { $configuration.CableConnected = $CableConnected }
        if ($PSBoundParameters.ContainsKey('PromiscuousModePolicy')) { $configuration.PromiscuousModePolicy = $PromiscuousModePolicy }
        if ($PSBoundParameters.ContainsKey('TraceEnabled')) { $configuration.TraceEnabled = $TraceEnabled }
        if ($PSBoundParameters.ContainsKey('TraceFile')) { $configuration.TraceFile = $TraceFile }
        if ($PSBoundParameters.ContainsKey('BootPriority')) { $configuration.BootPriority = $BootPriority }
        if ($PSBoundParameters.ContainsKey('BandwidthGroup')) { $configuration.BandwidthGroup = $BandwidthGroup }
        if ($PSBoundParameters.ContainsKey('CloudNetwork')) { $configuration.CloudNetwork = $CloudNetwork }
        if ($PSBoundParameters.ContainsKey('HostOnlyNetwork')) { $configuration.HostOnlyNetwork = $HostOnlyNetwork }
        if ($PSBoundParameters.ContainsKey('LineSpeed')) { $configuration.LineSpeed = $LineSpeed }
        if ($PSBoundParameters.ContainsKey('Properties')) {
            $propertyValues = [System.Collections.Generic.Dictionary[string,string]]::new()
            foreach ($propertyName in $Properties.Keys) {
                $propertyValues.Add([string]$propertyName, [string]$Properties[$propertyName])
            }
            $configuration.Properties = $propertyValues
        }

        if ($PSCmdlet.ShouldProcess($Machine.Name, "Configure network adapter slot $Slot")) {
            $Machine.SetNetworkAdapterConfiguration($Slot, $configuration)
            Get-VBoxMachineNetworkAdapter -Machine $Machine -Slot $Slot
        }
    }
}

function Get-VBoxMachineUsbController {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        foreach ($controller in $Machine.GetUsbControllers()) {
            [pscustomobject]@{
                MachineName = $Machine.Name
                Name = $controller.Name
                Type = $controller.Type
                UsbStandard = $controller.UsbStandard
                Machine = $Machine
            }
        }
    }
}

function Add-VBoxMachineUsbController {
    <#
    .SYNOPSIS
    Adds a USB controller and returns a disposable, release-matched IUSBController lease.
    .DESCRIPTION
    Registered machines are write-locked and saved automatically. Dispose the returned lease. For unregistered machines, save settings before registration.
    #>
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [ValidateNotNullOrEmpty()]
        [string]$Name,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxUsbControllerType]$Type,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )

    $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($Connection.Version)
    $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
        Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
        Select-Object -First 1
    if ($null -eq $interopAssembly) { throw 'VirtualBox.Interop is not loaded.' }
    $interfaceTypeName = $profile.InteropNamespace + '.IUSBController'
    $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
    if ($null -eq $interfaceType -or -not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
        $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
        throw "The selected release does not expose a generated IUSBController COM interface ('$interfaceTypeName')."
    }

    $accessor = [VirtualBox.Runtime.VirtualBoxMachine].GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance) |
        Where-Object { $_.Name -eq 'AddUsbControllerInterface' -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq 2 } |
        Select-Object -First 1
    if ($null -eq $accessor) { throw 'The runtime does not expose the typed USB controller add operation.' }
    $typedAccessor = $accessor.MakeGenericMethod(@($interfaceType))
    if ($PSCmdlet.ShouldProcess($Machine.Name, "Add USB controller '$Name' ($Type)")) {
        try { $lease = $typedAccessor.Invoke($Machine, [object[]]@($Name, $Type)) }
        catch [System.Reflection.TargetInvocationException] {
            if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
            throw
        }
        Write-Output -NoEnumerate $lease
    }
}

function Get-VBoxMachineUsbControllerInterface {
    <#
    .SYNOPSIS
    Gets a disposable, release-matched IUSBController COM interface lease by controller name.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [ValidateNotNullOrEmpty()]
        [string]$Name,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )

    $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($Connection.Version)
    $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
        Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
        Select-Object -First 1
    if ($null -eq $interopAssembly) { throw 'VirtualBox.Interop is not loaded.' }
    $interfaceTypeName = $profile.InteropNamespace + '.IUSBController'
    $interfaceType = $interopAssembly.GetType($interfaceTypeName, $false, $false)
    if ($null -eq $interfaceType -or -not $interfaceType.IsInterface -or -not $interfaceType.IsImport -or
        $interfaceType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false).Count -ne 1) {
        throw "The selected release does not expose a generated IUSBController COM interface ('$interfaceTypeName')."
    }

    $accessor = [VirtualBox.Runtime.VirtualBoxMachine].GetMethods([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance) |
        Where-Object { $_.Name -eq 'GetUsbControllerInterface' -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq 1 } |
        Select-Object -First 1
    if ($null -eq $accessor) { throw 'The runtime does not expose the typed USB controller lookup operation.' }
    $typedAccessor = $accessor.MakeGenericMethod(@($interfaceType))
    try { $lease = $typedAccessor.Invoke($Machine, [object[]]@($Name)) }
    catch [System.Reflection.TargetInvocationException] {
        if ($null -ne $_.Exception.InnerException) { throw $_.Exception.InnerException }
        throw
    }
    Write-Output -NoEnumerate $lease
}

function Get-VBoxMachineUsbControllerCount {
    <#
    .SYNOPSIS
    Gets the number of USB controllers of a specified type on a machine.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxUsbControllerType]$Type
    )
    $Machine.GetUsbControllerCountByType($Type)
}

function Remove-VBoxMachineUsbController {
    <#
    .SYNOPSIS
    Removes a USB controller by name.
    #>
    [CmdletBinding(SupportsShouldProcess=$true, ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)]
        [VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)]
        [ValidateNotNullOrEmpty()]
        [string]$Name
    )
    if ($PSCmdlet.ShouldProcess($Machine.Name, "Remove USB controller '$Name'")) {
        $Machine.RemoveUsbController($Name)
    }
}

function Get-VBoxMachineSharedFolder {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        foreach ($sharedFolder in $Machine.GetSharedFolders()) {
            [pscustomobject]@{
                MachineName = $Machine.Name
                Name = $sharedFolder.Name
                HostPath = $sharedFolder.HostPath
                Accessible = $sharedFolder.Accessible
                Writable = $sharedFolder.Writable
                AutoMount = $sharedFolder.AutoMount
                AutoMountPoint = $sharedFolder.AutoMountPoint
                LastAccessError = $sharedFolder.LastAccessError
                SymlinkPolicy = $sharedFolder.SymlinkPolicy
                Machine = $Machine
            }
        }
    }
}

function Add-VBoxMachineSharedFolder {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$HostPath,
        [bool]$Writable = $true,
        [switch]$AutoMount,
        [Parameter()][AllowEmptyString()][string]$AutoMountPoint = ''
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Create shared folder '$Name' from '$HostPath'")) {
            $Machine.CreateSharedFolder($Name, $HostPath, $Writable, $AutoMount.IsPresent, $AutoMountPoint)
            $Machine
        }
    }
}

function Remove-VBoxMachineSharedFolder {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Remove shared folder '$Name'")) {
            $Machine.RemoveSharedFolder($Name)
            $Machine
        }
    }
}

function Get-VBoxMachineGuestProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        $property = $Machine.GetGuestProperty($Name)
        [pscustomobject]@{
            MachineName = $Machine.Name
            Name = $property.Name
            Value = $property.Value
            TimeStamp = $property.TimeStamp
            Flags = $property.Flags
            Machine = $Machine
        }
    }
}

function Get-VBoxMachineGuestProperties {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter()][ValidateNotNullOrEmpty()][string]$Patterns = '*'
    )
    process {
        foreach ($property in $Machine.GetGuestProperties($Patterns)) {
            [pscustomobject]@{
                MachineName = $Machine.Name
                Name = $property.Name
                Value = $property.Value
                TimeStamp = $property.TimeStamp
                Flags = $property.Flags
                Machine = $Machine
            }
        }
    }
}

function Set-VBoxMachineGuestProperty {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value,
        [Parameter()][AllowEmptyString()][string]$Flags = ''
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set guest property '$Name'")) {
            $Machine.SetGuestProperty($Name, $Value, $Flags)
        }
    }
}

function Remove-VBoxMachineGuestProperty {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Delete guest property '$Name'")) {
            $Machine.DeleteGuestProperty($Name)
        }
    }
}

function Get-VBoxMachineGroups {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        foreach ($groupPath in $Machine.GetGroups()) {
            [pscustomobject]@{ Name = $Machine.Name; Group = $groupPath; Machine = $Machine }
        }
    }
}

function Get-VBoxMachineExtraData {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [ValidateNotNullOrEmpty()][string]$Key,
        [switch]$KeysOnly
    )
    process {
        if ($KeysOnly) {
            foreach ($extraDataKey in $Machine.GetExtraDataKeys()) {
                [pscustomobject]@{ Name = $Machine.Name; Key = $extraDataKey; Machine = $Machine }
            }
        }
        elseif ($PSBoundParameters.ContainsKey('Key')) {
            [pscustomobject]@{ Name = $Machine.Name; Key = $Key; Value = $Machine.GetExtraData($Key); Machine = $Machine }
        }
        else {
            foreach ($extraDataKey in $Machine.GetExtraDataKeys()) {
                [pscustomobject]@{ Name = $Machine.Name; Key = $extraDataKey; Value = $Machine.GetExtraData($extraDataKey); Machine = $Machine }
            }
        }
    }
}

function Set-VBoxMachineExtraData {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Key,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value
    )
    process {
        $operation = if ([string]::IsNullOrEmpty($Value)) { "Remove extra-data key '$Key'" } else { "Set extra-data key '$Key'" }
        if ($PSCmdlet.ShouldProcess($Machine.Name, $operation)) {
            $Machine.SetExtraData($Key, $Value)
        }
    }
}

function Get-VBoxMachineAcpiStatus {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        [pscustomobject]@{
            Name = $Machine.Name
            GuestEnteredAcpiMode = $Machine.GuestEnteredAcpiMode
            PowerButtonHandled = $Machine.PowerButtonHandled
            Machine = $Machine
        }
    }
}

function Get-VBoxMachineSummary {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine)
    process {
        [pscustomobject]@{
            Name = $Machine.Name
            Id = $Machine.Id
            Description = $Machine.Description
            OSTypeId = $Machine.OSTypeId
            State = $Machine.State
            SessionState = $Machine.SessionState
            SessionProcessId = $Machine.SessionProcessId
            CPUCount = $Machine.CPUCount
            MemorySizeMB = $Machine.MemorySize
            VRAMSizeMB = $Machine.VRAMSize
            CPUExecutionCap = $Machine.CPUExecutionCap
            SettingsFilePath = $Machine.SettingsFilePath
            SnapshotFolder = $Machine.SnapshotFolder
            Machine = $Machine
        }
    }
}

function Add-VBoxStorageController {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][ValidateSet('IDE','SATA','SCSI','Floppy','SAS','USB','PCIe','VirtioSCSI')][string]$Bus
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Add $Bus storage controller '$Name'")) {
            $busValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxStorageBus], $Bus, $true)
            $Machine.AddStorageController($Name, $busValue)
            $Machine
        }
    }
}

function Remove-VBoxStorageController {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Remove storage controller '$Name'")) {
            $Machine.RemoveStorageController($Name)
            $Machine
        }
    }
}

function Set-VBoxStorageControllerPortCount {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][ValidateScript({ $_ -gt 0 })][uint32]$PortCount
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set storage controller '$Name' port count to $PortCount")) {
            $Machine.SetStorageControllerPortCount($Name, $PortCount)
            $Machine
        }
    }
}

function Set-VBoxStorageControllerType {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][ValidateSet('LsiLogic','BusLogic','IntelAhci','PIIX3','PIIX4','ICH6','I82078','LsiLogicSas','USB','NVMe','VirtioSCSI')][string]$ControllerType
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set storage controller '$Name' type to $ControllerType")) {
            $typeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxStorageControllerType], $ControllerType, $true)
            $Machine.SetStorageControllerType($Name, $typeValue)
            $Machine
        }
    }
}

function Set-VBoxStorageControllerUseHostIOCache {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][bool]$Enabled
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set storage controller '$Name' host I/O cache to $Enabled")) {
            $Machine.SetStorageControllerUseHostIOCache($Name, $Enabled)
            $Machine
        }
    }
}

function Set-VBoxStorageControllerBootable {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][bool]$Bootable
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set storage controller '$Name' bootable to $Bootable")) {
            $Machine.SetStorageControllerBootable($Name, $Bootable)
            $Machine
        }
    }
}

function Open-VBoxMedium {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Location,
        [ValidateSet('HardDisk','DVD','Floppy')][string]$DeviceType = 'HardDisk',
        [ValidateSet('ReadOnly','ReadWrite')][string]$AccessMode = 'ReadWrite',
        [switch]$ForceNewUuid,
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    $deviceTypeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxDeviceType], $DeviceType, $true)
    $accessModeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxAccessMode], $AccessMode, $true)
    $Connection.OpenMedium($Location, $deviceTypeValue, $accessModeValue, $ForceNewUuid.IsPresent)
}

function New-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Format,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Location,
        [ValidateSet('HardDisk','DVD','Floppy')][string]$DeviceType = 'HardDisk',
        [ValidateSet('ReadOnly','ReadWrite')][string]$AccessMode = 'ReadWrite',
        [VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($PSCmdlet.ShouldProcess($Location, "Create $DeviceType medium using $Format format")) {
        if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
        $deviceTypeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxDeviceType], $DeviceType, $true)
        $accessModeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxAccessMode], $AccessMode, $true)
        $Connection.CreateMedium($Format, $Location, $accessModeValue, $deviceTypeValue)
    }
}

function Close-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium)
    process {
        if ($PSCmdlet.ShouldProcess($Medium.Location, 'Close and release VirtualBox medium')) {
            $Medium.Dispose()
        }
    }
}

function Add-VBoxMediumAttachment {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ControllerName,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][int]$Port,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][int]$Device,
        [ValidateSet('Floppy','DVD','HardDisk','Network','USB','SharedFolder','Graphics3D')][string]$DeviceType = 'HardDisk',
        [VirtualBox.Runtime.VirtualBoxMedium]$Medium
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Attach $DeviceType device to '$ControllerName' port $Port device $Device")) {
            $deviceTypeValue = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxDeviceType], $DeviceType, $true)
            $Machine.AttachDevice($ControllerName, $Port, $Device, $deviceTypeValue, $Medium)
            $Machine
        }
    }
}

function Remove-VBoxMediumAttachment {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ControllerName,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][int]$Port,
        [Parameter(Mandatory=$true)][ValidateRange(0,2147483647)][int]$Device
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Detach device from '$ControllerName' port $Port device $Device")) {
            $Machine.DetachDevice($ControllerName, $Port, $Device)
            $Machine
        }
    }
}

Initialize-VirtualBoxModule


function Get-VBoxMachineNetworkAdapterProperty {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        [pscustomobject]@{
            MachineName = $Machine.Name
            Slot = $Slot
            Name = $Name
            Value = $Machine.GetNetworkAdapterProperty($Slot, $Name)
        }
    }
}

function Set-VBoxMachineNetworkAdapterProperty {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set network adapter slot $Slot property '$Name'")) {
            $Machine.SetNetworkAdapterProperty($Slot, $Name, $Value)
            Get-VBoxMachineNetworkAdapterProperty -Machine $Machine -Slot $Slot -Name $Name
        }
    }
}


function ConvertTo-VBoxNatEngineConfiguration {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][System.Collections.IDictionary]$Configuration
    )

    $converted = [VirtualBox.Runtime.VirtualBoxNatEngineConfiguration]::new()
    foreach ($entry in $Configuration.GetEnumerator()) {
        $name = [string]$entry.Key
        if ($name -eq 'NetworkSettings') {
            if ($entry.Value -is [VirtualBox.Runtime.VirtualBoxNatNetworkSettings]) {
                $converted.NetworkSettings = $entry.Value
                continue
            }
            if ($entry.Value -isnot [System.Collections.IDictionary]) {
                throw "NetworkSettings must be a VirtualBoxNatNetworkSettings instance or a hashtable."
            }

            $settings = [VirtualBox.Runtime.VirtualBoxNatNetworkSettings]::new()
            foreach ($setting in $entry.Value.GetEnumerator()) {
                $property = $settings.GetType().GetProperty([string]$setting.Key)
                if ($null -eq $property) {
                    throw "Unknown NAT network setting '$($setting.Key)'."
                }
                $property.SetValue($settings, [uint32]$setting.Value, $null)
            }
            $converted.NetworkSettings = $settings
            continue
        }

        $property = $converted.GetType().GetProperty($name)
        if ($null -eq $property) {
            throw "Unknown NAT engine configuration property '$name'."
        }

        $value = $entry.Value
        if ($null -ne $value) {
            $targetType = [Nullable]::GetUnderlyingType($property.PropertyType)
            if ($null -eq $targetType) { $targetType = $property.PropertyType }

            switch ($targetType.FullName) {
                'VirtualBox.Runtime.VirtualBoxNatAliasMode' {
                    if ($value -is [string]) {
                        $value = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxNatAliasMode], $value, $true)
                    }
                    else {
                        $value = [VirtualBox.Runtime.VirtualBoxNatAliasMode][uint32]$value
                    }
                }
                'System.UInt32' { $value = [uint32]$value }
                'System.Boolean' { $value = [bool]$value }
                'System.String' { $value = [string]$value }
                default { throw "Unsupported value type for NAT engine property '$name'." }
            }
        }
        $property.SetValue($converted, $value, $null)
    }

    return $converted
}

function Get-VBoxMachineNetworkAdapterNatEngine {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot
    )
    process {
        $natEngine = $Machine.GetNetworkAdapterNatEngine($Slot)
        [pscustomobject]@{
            MachineName = $Machine.Name
            Slot = $Slot
            Network = $natEngine.Network
            HostIP = $natEngine.HostIP
            TFTPPrefix = $natEngine.TFTPPrefix
            TFTPBootFile = $natEngine.TFTPBootFile
            TFTPNextServer = $natEngine.TFTPNextServer
            AliasMode = $natEngine.AliasMode
            DNSPassDomain = $natEngine.DNSPassDomain
            DNSProxy = $natEngine.DNSProxy
            DNSUseHostResolver = $natEngine.DNSUseHostResolver
            Redirects = $natEngine.Redirects
            NetworkSettings = $natEngine.NetworkSettings
            LocalhostReachable = $natEngine.LocalhostReachable
            ForwardBroadcast = $natEngine.ForwardBroadcast
            EnableTFTP = $natEngine.EnableTFTP
            NatMRU = $natEngine.NatMRU
            IPv6Enabled = $natEngine.IPv6Enabled
            IPv6Prefix = $natEngine.IPv6Prefix
            Machine = $Machine
        }
    }
}

function Set-VBoxMachineNetworkAdapterNatEngine {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter(Mandatory=$true)][System.Collections.IDictionary]$Configuration
    )
    process {
        $converted = ConvertTo-VBoxNatEngineConfiguration -Configuration $Configuration
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Set NAT engine settings for network adapter slot $Slot")) {
            $Machine.SetNetworkAdapterNatEngineConfiguration($Slot, $converted)
            $Machine.SaveSettings()
            Get-VBoxMachineNetworkAdapterNatEngine -Machine $Machine -Slot $Slot
        }
    }
}

function Add-VBoxMachineNetworkAdapterNatRedirect {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter()][AllowEmptyString()][string]$Name = '',
        [Parameter(Mandatory=$true)][ValidateSet('UDP','TCP')][string]$Protocol,
        [Parameter()][AllowEmptyString()][string]$HostIP = '',
        [Parameter(Mandatory=$true)][uint16]$HostPort,
        [Parameter()][AllowEmptyString()][string]$GuestIP = '',
        [Parameter(Mandatory=$true)][uint16]$GuestPort
    )
    process {
        $natProtocol = if ($Protocol -eq 'UDP') {
            [VirtualBox.Runtime.VirtualBoxNatProtocol]::Udp
        }
        else {
            [VirtualBox.Runtime.VirtualBoxNatProtocol]::Tcp
        }
        $redirect = [VirtualBox.Runtime.VirtualBoxNatRedirect]::new($Name, $natProtocol, $HostIP, $HostPort, $GuestIP, $GuestPort)
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Add NAT redirect '$Name' to network adapter slot $Slot")) {
            $Machine.AddNetworkAdapterNatRedirect($Slot, $redirect)
            $Machine.SaveSettings()
            Get-VBoxMachineNetworkAdapterNatEngine -Machine $Machine -Slot $Slot
        }
    }
}

function Remove-VBoxMachineNetworkAdapterNatRedirect {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][uint32]$Slot,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Name
    )
    process {
        if ($PSCmdlet.ShouldProcess($Machine.Name, "Remove NAT redirect '$Name' from network adapter slot $Slot")) {
            $Machine.RemoveNetworkAdapterNatRedirect($Slot, $Name)
            $Machine.SaveSettings()
            Get-VBoxMachineNetworkAdapterNatEngine -Machine $Machine -Slot $Slot
        }
    }
}

function Get-VBoxMediumShouldProcessTarget {
    param([Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium, [switch]$WhatIf)
    if ($WhatIf) { return $Medium.GetType().Name }
    return $Medium.Location
}

function Lock-VBoxMediumRead {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium)
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), 'Acquire VirtualBox medium read lock')) {
            $Medium.LockRead()
        }
    }
}

function Lock-VBoxMediumWrite {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium)
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), 'Acquire VirtualBox medium write lock')) {
            $Medium.LockWrite()
        }
    }
}

function Unlock-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMediumLock]$Lock)
    process {
        if ($PSCmdlet.ShouldProcess($Lock.Mode.ToString(), 'Release VirtualBox medium lock')) {
            $Lock.Dispose()
        }
    }
}

function Merge-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Target
    )
    process {
        $sourceTarget = Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference
        $destinationTarget = Get-VBoxMediumShouldProcessTarget -Medium $Target -WhatIf:$WhatIfPreference
        if ($PSCmdlet.ShouldProcess("$sourceTarget -> $destinationTarget", 'DESTRUCTIVELY merge and invalidate source medium')) {
            $Medium.MergeTo($Target)
        }
    }
}

function Copy-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Target,
        [VirtualBox.Runtime.VirtualBoxMedium]$Parent,
        [string[]]$Variant
    )
    process {
        $sourceTarget = Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference
        $destinationTarget = Get-VBoxMediumShouldProcessTarget -Medium $Target -WhatIf:$WhatIfPreference
        if ($null -ne $Parent) {
            $parentTarget = Get-VBoxMediumShouldProcessTarget -Medium $Parent -WhatIf:$WhatIfPreference
            $destinationTarget = "$destinationTarget (parent: $parentTarget)"
        }
        if ($PSCmdlet.ShouldProcess("$sourceTarget -> $destinationTarget", 'Clone VirtualBox medium')) {
            $Medium.CloneTo($Target, $Variant, $Parent)
        }
    }
}

function Copy-VBoxMediumBase {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Target,
        [string[]]$Variant
    )
    process {
        $sourceTarget = Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference
        $destinationTarget = Get-VBoxMediumShouldProcessTarget -Medium $Target -WhatIf:$WhatIfPreference
        if ($PSCmdlet.ShouldProcess("$sourceTarget -> $destinationTarget", 'Create VirtualBox base-medium clone')) {
            $Medium.CloneToBase($Target, $Variant)
        }
    }
}

function Resize-VBoxMediumClone {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Target,
        [Parameter(Mandatory=$true)][long]$LogicalSize,
        [VirtualBox.Runtime.VirtualBoxMedium]$Parent,
        [string[]]$Variant
    )
    process {
        $sourceTarget = Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference
        $destinationTarget = Get-VBoxMediumShouldProcessTarget -Medium $Target -WhatIf:$WhatIfPreference
        if ($null -ne $Parent) {
            $parentTarget = Get-VBoxMediumShouldProcessTarget -Medium $Parent -WhatIf:$WhatIfPreference
            $destinationTarget = "$destinationTarget (parent: $parentTarget)"
        }
        if ($PSCmdlet.ShouldProcess("$sourceTarget -> $destinationTarget ($LogicalSize bytes)", 'Resize and clone VirtualBox medium')) {
            $Medium.ResizeAndCloneTo($Target, $LogicalSize, $Variant, $Parent)
        }
    }
}

function New-VBoxMediumStorage {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][ValidateRange(1,[long]::MaxValue)][long]$LogicalSize,
        [Parameter()][ValidateSet('Standard','VmdkSplit2G','VmdkRawDisk','VmdkStreamOptimized','VmdkESX','VdiZeroExpand','Fixed','Diff','Formatted','NoCreateDir')][string[]]$Variants = @('Standard')
    )
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), "Create $LogicalSize bytes of backing storage")) {
            $Medium.CreateBaseStorage($LogicalSize, $Variants)
        }
    }
}

function New-VBoxDifferencingMediumStorage {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxMedium]$TargetMedium,
        [Parameter()][ValidateSet('Standard','VmdkSplit2G','VmdkRawDisk','VmdkStreamOptimized','VmdkESX','VdiZeroExpand','Fixed','Diff','Formatted','NoCreateDir')][string[]]$Variants = @('Standard')
    )
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $TargetMedium -WhatIf:$WhatIfPreference), "Create differencing storage based on $((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference))")) {
            $Medium.CreateDiffStorage($TargetMedium, $Variants)
        }
    }
}

function Remove-VBoxMediumStorage {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium)
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), 'Delete VirtualBox medium backing storage')) {
            $Medium.DeleteStorage()
        }
    }
}

function Resize-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][ValidateRange(1,[long]::MaxValue)][long]$LogicalSize
    )
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), "Resize medium to $LogicalSize bytes")) {
            $Medium.Resize($LogicalSize)
        }
    }
}

function Compact-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium)
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium -WhatIf:$WhatIfPreference), 'Compact VirtualBox medium backing storage')) {
            $Medium.Compact()
        }
    }
}

function Move-VBoxMedium {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMedium]$Medium,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Location
    )
    process {
        if ($PSCmdlet.ShouldProcess((Get-VBoxMediumShouldProcessTarget -Medium $Medium), "Move VirtualBox medium to '$Location'")) {
            $Medium.MoveTo($Location)
        }
    }
}

function Get-VBoxGuestSessionFileHandle {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process { $Session.GetFileHandles() }
}

function Get-VBoxGuestSessionDirectoryName {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestSession]$Session)
    process { $Session.GetDirectoryNames() }
}

function Register-VBoxGuestDirectoryEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectory]$Directory,
        [VirtualBox.Runtime.VirtualBoxGuestDirectoryEventType[]]$EventType
    )
    process {
        if ($null -eq $EventType -or $EventType.Count -eq 0) { $Directory.SubscribeEvents() }
        else { $Directory.SubscribeEvents($EventType) }
    }
}

function Wait-VBoxGuestDirectoryEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectoryEventSubscription]$Subscription,
        [ValidateRange(0,2147483647)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Subscription.WaitForEvent($TimeoutMilliseconds) }
}

function Unregister-VBoxGuestDirectoryEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestDirectoryEventSubscription]$Subscription
    )
    process { $Subscription.Dispose() }
}

function Register-VBoxGuestProcessEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcess]$Process,
        [VirtualBox.Runtime.VirtualBoxGuestProcessEventType[]]$EventType
    )
    process {
        if ($null -eq $EventType -or $EventType.Count -eq 0) { $Process.SubscribeEvents() }
        else { $Process.SubscribeEvents($EventType) }
    }
}

function Wait-VBoxGuestProcessEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcessEventSubscription]$Subscription,
        [ValidateRange(0,2147483647)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Subscription.WaitForEvent($TimeoutMilliseconds) }
}

function Unregister-VBoxGuestProcessEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxGuestProcessEventSubscription]$Subscription
    )
    process { $Subscription.Dispose() }
}


function Register-VBoxHostUpdateAgentEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentKind]$Kind,
        [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType[]]$EventType,
        [Parameter()][VirtualBox.Runtime.VirtualBoxConnection]$Connection
    )
    if ($null -eq $Connection) { $Connection = Get-DefaultVirtualBoxConnection }
    if ($null -eq $EventType -or $EventType.Count -eq 0) {
        $EventType = [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType[]]@(
            [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType]::OnUpdateAgentAvailable,
            [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType]::OnUpdateAgentError,
            [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType]::OnUpdateAgentSettingsChanged,
            [VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType]::OnUpdateAgentStateChanged
        )
    }
    [VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::SubscribeToHostUpdateAgentEvents($Connection, $Kind, $EventType)
}

function Wait-VBoxHostUpdateAgentEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventSubscription]$Subscription,
        [ValidateRange(0,2147483647)][uint32]$TimeoutMilliseconds = 30000
    )
    process { $Subscription.WaitForEvent($TimeoutMilliseconds) }
}

function Unregister-VBoxHostUpdateAgentEvent {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventSubscription]$Subscription)
    process { $Subscription.Dispose() }
}

Export-ModuleMember -Function Close-VBoxGuestDirectory,Reset-VBoxGuestDirectory,Read-VBoxGuestDirectory,Open-VBoxGuestDirectory,Register-VBoxGuestFileEvent,Wait-VBoxGuestFileEvent,Unregister-VBoxGuestFileEvent,Read-VBoxGuestFileHandleAt,Write-VBoxGuestFileHandleAt,Set-VBoxGuestFileAcl,Get-VBoxGuestFileHandleObjectInformation,Get-VBoxGuestFileHandleInformation,Open-VBoxGuestFile,Open-VBoxGuestFileEx,New-VBoxGuestTemporaryFile,Read-VBoxGuestFileHandle,Write-VBoxGuestFileHandle,Seek-VBoxGuestFileHandle,Get-VBoxGuestFileHandleLength,Set-VBoxGuestFileHandleLength,Close-VBoxGuestFileHandle,Connect-VirtualBox,Disconnect-VirtualBox,Get-VBoxVersion,Get-VBoxComInterface,Get-VBoxNetworkAdapter,Get-VBoxNetworkAdapterInterface,Get-VBoxMachine,New-VBoxMachine,Open-VBoxMachine,Register-VBoxMachine,Set-VBoxMachine,Remove-VBoxMachine,Get-VBoxStorageController,Get-VBoxStorageControllerInterface,Add-VBoxStorageController,Remove-VBoxStorageController,Set-VBoxStorageControllerPortCount,Set-VBoxStorageControllerType,Set-VBoxStorageControllerUseHostIOCache,Set-VBoxStorageControllerBootable,Get-VBoxMediumAttachment,Open-VBoxMedium,New-VBoxMedium,Get-VBoxMedium,Get-VBoxRegisteredMedium,ConvertTo-VBoxComInterface,Close-VBoxMedium,Add-VBoxMediumAttachment,Remove-VBoxMediumAttachment,Get-VBoxMachineSummary,Get-VBoxMachineAcpiStatus,Get-VBoxMachineConfiguration,Get-VBoxMachineExtraData,Set-VBoxMachineExtraData,Get-VBoxMachineGroups,Get-VBoxCurrentSnapshot,Get-VBoxSnapshot,Restore-VBoxSnapshot,Get-VBoxHostUsbDevice,Add-VBoxHostUsbDeviceSource,Remove-VBoxHostUsbDeviceSource,Set-VBoxHostOnlyNetworkInterfaceIPv4,Set-VBoxHostOnlyNetworkInterfaceIPv6,Enable-VBoxHostOnlyNetworkInterfaceDHCP,Invoke-VBoxHostOnlyNetworkInterfaceDHCPRediscovery,New-VBoxHostOnlyNetworkInterface,Remove-VBoxHostOnlyNetworkInterface,Get-VBoxHostNetworkInterface,Get-VBoxDHCPServer,Set-VBoxDHCPServer,New-VBoxDHCPServer,Remove-VBoxDHCPServer,Start-VBoxDHCPServer,Stop-VBoxDHCPServer,Restart-VBoxDHCPServer,New-VBoxCloudProfile,Set-VBoxCloudProfile,Remove-VBoxCloudProfile,Get-VBoxGlobalExtraData,Set-VBoxGlobalExtraData,Get-VBoxCloudProfileProperty,Get-VBoxCloudProfile,Get-VBoxCloudProvider,Get-VBoxCloudNetwork,New-VBoxCloudNetwork,Remove-VBoxCloudNetwork,Set-VBoxCloudNetwork,Get-VBoxHostOnlyNetwork,New-VBoxHostOnlyNetwork,Remove-VBoxHostOnlyNetwork,Set-VBoxHostOnlyNetwork,Get-VBoxExtensionPack,Install-VBoxExtensionPack,Uninstall-VBoxExtensionPack,Get-VBoxNATNetwork,New-VBoxNATNetwork,Remove-VBoxNATNetwork,Set-VBoxNATNetwork,Start-VBoxNATNetwork,Stop-VBoxNATNetwork,Get-VBoxNATPortForwardRule,Add-VBoxNATPortForwardRule,Remove-VBoxNATPortForwardRule,Get-VBoxMachineGuestProperty,Get-VBoxMachineSharedFolder,Add-VBoxMachineSharedFolder,Remove-VBoxMachineSharedFolder,Get-VBoxMachineUsbController,Add-VBoxMachineUsbController,Get-VBoxMachineUsbControllerInterface,Get-VBoxMachineUsbControllerCount,Remove-VBoxMachineUsbController,Get-VBoxMachineUsbDeviceFilter,Add-VBoxMachineUsbDeviceFilter,Set-VBoxMachineUsbDeviceFilter,Remove-VBoxMachineUsbDeviceFilter,Get-VBoxHostUsbDeviceFilter,Add-VBoxHostUsbDeviceFilter,Set-VBoxHostUsbDeviceFilter,Remove-VBoxHostUsbDeviceFilter,Get-VBoxMachineNetworkAdapter,Set-VBoxMachineNetworkAdapter,Get-VBoxMachineNetworkAdapterProperty,Set-VBoxMachineNetworkAdapterProperty,Get-VBoxMachineNetworkAdapterNatEngine,Set-VBoxMachineNetworkAdapterNatEngine,Add-VBoxMachineNetworkAdapterNatRedirect,Remove-VBoxMachineNetworkAdapterNatRedirect,Get-VBoxMachineGuestProperties,Set-VBoxMachineGuestProperty,Remove-VBoxMachineGuestProperty,Get-VBoxHost,Get-VBoxSystemProperties,Get-VBoxHostInfo,Get-VBoxHostUpdateAgentInfo,Invoke-VBoxHostUpdateAgentOperation,Set-VBoxHostUpdateAgent,Find-VBoxHostUsbDeviceById,Find-VBoxHostUsbDeviceByAddress,Find-VBoxHostNetworkInterfaceByName,Find-VBoxHostNetworkInterfaceById,Find-VBoxHostNetworkInterfacesOfType,Find-VBoxHostDVDDrive,Find-VBoxHostFloppyDrive,Get-VBoxHostAudioDeviceProperty,Get-VBoxHostProcessorSpeed,Get-VBoxHostProcessorDescription,Test-VBoxHostProcessorFeature,New-VBoxHostMacAddress,Get-VBoxHostUtcTime,Get-VBoxHostArchitecture,Get-VBoxHostProcessorCpuidLeaf,Test-VBoxHostExecutionEngineSupport,Get-VBoxSystemPropertiesInfo,Start-VBoxMachine,Stop-VBoxMachine,Suspend-VBoxMachine,Resume-VBoxMachine,Reset-VBoxMachine,Send-VBoxPowerButton,Send-VBoxSleepButton,Save-VBoxMachineState,New-VBoxSnapshot,Remove-VBoxSnapshot,Wait-VBoxOperation,New-VBoxMediumStorage,New-VBoxDifferencingMediumStorage,Copy-VBoxMedium,Copy-VBoxMediumBase,Resize-VBoxMediumClone,Lock-VBoxMediumRead,Lock-VBoxMediumWrite,Unlock-VBoxMedium,Remove-VBoxMediumStorage,Resize-VBoxMedium,Compact-VBoxMedium,Move-VBoxMedium,Merge-VBoxMedium,Get-VBoxMachinePerformanceConfiguration,Set-VBoxMachinePerformanceConfiguration,Get-VBoxMachineGraphicsConfiguration,Set-VBoxMachineGraphicsConfiguration,Get-VBoxMachineAudioConfiguration,Set-VBoxMachineAudioConfiguration,Get-VBoxMachineSerialPort,Set-VBoxMachineSerialPort,Get-VBoxMachineParallelPort,Set-VBoxMachineParallelPort,Get-VBoxMachineBootOrder,Set-VBoxMachineBootOrder,Get-VBoxMachineFirmwareConfiguration,Set-VBoxMachineFirmwareConfiguration,Open-VBoxMachineSession,Get-VBoxGuestInformation,Close-VBoxMachineSession,New-VBoxGuestSession,Get-VBoxGuestSessionInformation,Get-VBoxGuestSessionPath,Set-VBoxGuestSessionCurrentDirectory,Get-VBoxGuestSessionEnvironment,Set-VBoxGuestSessionEnvironmentChanges,Wait-VBoxGuestSessionAny,Close-VBoxGuestSession,Test-VBoxGuestFile,Test-VBoxGuestDirectory,Get-VBoxGuestFileSize,Set-VBoxGuestFileSize,Read-VBoxGuestFileAt,Write-VBoxGuestFileAt,Get-VBoxGuestFreeSpace,Start-VBoxGuestProcess,Start-VBoxGuestProcessEx,Read-VBoxGuestProcessOutput,Write-VBoxGuestProcessInput,Get-VBoxGuestProcessId,Get-VBoxGuestProcess,Get-VBoxGuestProcessInformation,Wait-VBoxGuestProcessAny,Wait-VBoxGuestProcess,Stop-VBoxGuestProcess,Copy-VBoxGuestFileFromGuest,Copy-VBoxGuestFileToGuest,New-VBoxGuestDirectory,Remove-VBoxGuestDirectory,Remove-VBoxGuestFileSystemObject,Get-VBoxGuestDirectoryEntry,Get-VBoxGuestFileInformation,Get-VBoxGuestFileSystemInformation,Remove-VBoxGuestFileSystemObjects,Move-VBoxGuestFileSystemObjects,Copy-VBoxGuestFileSystemObjects,Set-VBoxGuestFileSystemObjectAcl,Get-VBoxGuestSymbolicLinkTarget,New-VBoxGuestSymbolicLink,New-VBoxGuestTemporaryDirectory,Get-VBoxGuestBaseEnvironmentVariable,Remove-VBoxGuestEnvironmentVariable,Set-VBoxGuestEnvironmentVariable,Test-VBoxGuestBaseEnvironmentVariable,Read-VBoxGuestFile,Rename-VBoxGuestFileSystemObject,Move-VBoxGuestFileSystemObject,Test-VBoxGuestFileSystemObject,Test-VBoxGuestSymbolicLink,Write-VBoxGuestFile,Copy-VBoxGuestFileSystemObjectsFromGuest,Copy-VBoxGuestFileSystemObjectsToGuest,Copy-VBoxGuestFile,Copy-VBoxGuestDirectory,Copy-VBoxGuestDirectoryFromGuest,Copy-VBoxGuestDirectoryToGuest,Get-VBoxGuestSessionFileHandle,Get-VBoxGuestSessionDirectoryName,Register-VBoxGuestDirectoryEvent,Wait-VBoxGuestDirectoryEvent,Unregister-VBoxGuestDirectoryEvent,Register-VBoxGuestProcessEvent,Wait-VBoxGuestProcessEvent,Unregister-VBoxGuestProcessEvent,Register-VBoxHostUpdateAgentEvent,Wait-VBoxHostUpdateAgentEvent,Unregister-VBoxHostUpdateAgentEvent
