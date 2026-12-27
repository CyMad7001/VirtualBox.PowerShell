# VirtualBox.PowerShell module

The module provides PowerShell 5.1 and PowerShell 7 commands over the versioned VirtualBox COM interop and runtime assemblies. COM automation is supported on Windows only; a compatible Oracle VirtualBox installation must be installed and registered.

## Build the module payload

From the repository root, run:

```powershell
./tools/Build-PowerShellModule.ps1
```

This builds the `netstandard2.0` interop/runtime assemblies and places them under `module/VirtualBox.PowerShell/lib/netstandard2.0`.

## Quick start

```powershell
Import-Module ./module/VirtualBox.PowerShell/VirtualBox.PowerShell.psd1 -Force
$connection = Connect-VirtualBox
# Select a supported release family explicitly when needed:
# $connection = Connect-VirtualBox -ApiVersion '6.1.50'
# Supported families: 6.1, 7.0, 7.1 and 7.2 (default: 7.2.24).
Get-VBoxVersion
$machines = Get-VBoxMachine
$machine = $machines | Select-Object -First 1
# Managed machine properties include SettingsFilePath, SnapshotFolder, CPUExecutionCap and VRAMSize (video memory in MB).
$machine | Format-List Name, SettingsFilePath, SnapshotFolder, CPUExecutionCap, VRAMSize
$machines | Format-Table Name, Id, State, CPUCount, MemorySizeMB, VRAMSizeMB, CPUExecutionCap

# Look up a machine by its VirtualBox UUID (exact match).
Get-VBoxMachine -Id '01234567-89ab-cdef-0123-456789abcdef'

# Filter inventory by name, machine state, or guest operating-system type.
Get-VBoxMachine -Name 'Development'
Get-VBoxMachine -State Running
Get-VBoxMachine -State PoweredOff
Get-VBoxMachine -OSTypeId 'Ubuntu_64'

# Start returns an asynchronous progress object. Wait explicitly.
$progress = $machines | Where-Object Name -eq 'Development' | Start-VBoxMachine -Frontend headless
Wait-VBoxOperation $progress

# Snapshot operations are asynchronous too.
$snapshot = $machines[0] | New-VBoxSnapshot -Name 'Before maintenance'
Wait-VBoxOperation $snapshot

# Pause/resume/reset are synchronous VM execution controls.
$machine = $machines | Where-Object Name -eq 'Development'
$machine | Suspend-VBoxMachine
$machine | Resume-VBoxMachine
$machine | Reset-VBoxMachine -WhatIf

# These send guest ACPI button events (guest OS support is required).
$machine | Send-VBoxPowerButton -WhatIf
$machine | Send-VBoxSleepButton -WhatIf

Disconnect-VirtualBox $connection
```

`Stop-VBoxMachine` invokes VirtualBox `PowerDown` (an immediate power-off, not a guest OS shutdown). `Suspend-VBoxMachine` and `Resume-VBoxMachine` map to the VirtualBox pause/resume controls; `Reset-VBoxMachine` resets the running VM. `Send-VBoxPowerButton` and `Send-VBoxSleepButton` send ACPI button events to the guest; their effect depends on guest OS/ACPI support. When the VM is running, `Get-VBoxMachineAcpiStatus` reports the machine's `GuestEnteredAcpiMode` and `PowerButtonHandled` status values. The underlying machine object also exposes these properties directly. These controls are synchronous. `Save-VBoxMachineState` requests a saved state and returns progress. Destructive and state-changing commands support `-WhatIf`/`-Confirm` where appropriate. Always wait for returned progress objects and dispose connections when finished.

## Commands

- `Connect-VirtualBox`, `Disconnect-VirtualBox`
- `Get-VBoxVersion`, `Get-VBoxMachine` (supports `-Name`, exact UUID `-Id`, `-State`, and `-OSTypeId` filters), `Get-VBoxMachineSummary`, `Get-VBoxMachineConfiguration`, `Get-VBoxMachineExtraData`, `Get-VBoxMachineGroups`
- `Get-VBoxHost`, `Get-VBoxSystemProperties`
- `Get-VBoxHostInfo`, `Get-VBoxSystemPropertiesInfo` (release-neutral managed snapshots; the original commands continue to return COM object leases)
- `New-VBoxMachine`, `Register-VBoxMachine`, `Start-VBoxMachine`, `Stop-VBoxMachine`, `Suspend-VBoxMachine`, `Resume-VBoxMachine`, `Reset-VBoxMachine`, `Send-VBoxPowerButton`, `Send-VBoxSleepButton`
- `Save-VBoxMachineState`, `New-VBoxSnapshot`, `Remove-VBoxSnapshot`, `Wait-VBoxOperation`
- `Open-VBoxMedium`, `New-VBoxMedium`, `New-VBoxMediumStorage`, `New-VBoxDifferencingMediumStorage`, `Merge-VBoxMedium`, `Copy-VBoxMedium`, `Copy-VBoxMediumBase`, `Resize-VBoxMediumClone`, `Lock-VBoxMediumRead`, `Lock-VBoxMediumWrite`, `Unlock-VBoxMedium`, `Remove-VBoxMediumStorage`, `Resize-VBoxMedium`, `Compact-VBoxMedium`, `Move-VBoxMedium`, `Get-VBoxMedium`, `Get-VBoxRegisteredMedium`, `Close-VBoxMedium`, `Add-VBoxMediumAttachment`, `Remove-VBoxMediumAttachment`


## Storage inventory

Inspect a machine's storage controllers and attached media without retaining release-specific COM interfaces:

```powershell
$machine = Get-VBoxMachine | Select-Object -First 1
$machine | Get-VBoxStorageController | Format-Table Name, Bus, ControllerType, PortCount, MaxPortCount
$machine | Get-VBoxMediumAttachment | Format-Table Controller, Port, Device, DeviceType, MediumLocation
```

Controller snapshots include bus, controller type, port limits, instance, host I/O cache and bootable flags. Attachment snapshots include device coordinates and, when a medium is present, its identifier, location, name, format, state and type. Empty drive slots have null medium metadata.

## Create media definitions

`New-VBoxMedium` creates a medium definition with the connected VirtualBox installation's `CreateMedium` API. It returns an owned `VirtualBoxMedium` handle and supports `-WhatIf`/`-Confirm`. Creating the definition does not allocate backing storage; disk creation and cloning are separate medium operations. The selected format must be installed and supported by the VirtualBox host.

```powershell
$medium = New-VBoxMedium -Format VDI `
    -Location 'D:\VirtualMachines\Data.vdi' `
    -DeviceType HardDisk -AccessMode ReadWrite `
    -Connection $connection
try {
    $medium | Format-List Id, Name, Format, Location, DeviceType
}
finally {
    $medium.Dispose()
}
```

Disposing the returned handle closes the medium definition. Do not confuse `New-VBoxMedium` with creating a disk file: no storage is allocated by this command.

For a hard disk, `New-VBoxMediumStorage` allocates backing storage and returns a disposable `VirtualBoxProgress`. It accepts `-LogicalSize` in bytes and `-Variants` as `MediumVariant` names (`Standard` is the default). Variant values are passed to COM as a typed enum SAFEARRAY, not strings. The command supports `-WhatIf`/`-Confirm`:

```powershell
$create = New-VBoxMediumStorage -Medium $medium -LogicalSize 16GB -Variants Standard
try { $create.WaitForCompletion() } finally { $create.Dispose() }

$resize = Resize-VBoxMedium -Medium $medium -LogicalSize 32GB
try { $resize.WaitForCompletion() } finally { $resize.Dispose() }

$compact = Compact-VBoxMedium -Medium $medium
try { $compact.WaitForCompletion() } finally { $compact.Dispose() }

$move = Move-VBoxMedium -Medium $medium -Location 'D:\VirtualMachines\Data-moved.vdi'
try { $move.WaitForCompletion() } finally { $move.Dispose() }
```

`New-VBoxDifferencingMediumStorage` creates an empty differencing image based on a parent medium. Its target must be a distinct, newly created medium that has no backing storage yet. Keep both parent and target medium handles open until the returned progress operation completes:

```powershell
$child = New-VBoxMedium -Format VDI -Location 'D:\VirtualMachines\Data-child.vdi'
$diff = New-VBoxDifferencingMediumStorage -Medium $medium -TargetMedium $child -Variants Standard
try { $diff.WaitForCompletion() } finally { $diff.Dispose() }
```

`Remove-VBoxMediumStorage` deletes a medium's backing storage and returns progress; remove child media before their parent. The medium definition remains open after storage deletion; dispose each `VirtualBoxMedium` handle when finished. The equivalent `CreateBaseStorage`, `CreateDiffStorage`, `Resize`, `Compact`, `MoveTo` and `DeleteStorage` methods remain available to .NET callers.

Use `Get-VBoxRegisteredMedium` to inspect the host's registered media independently of machine attachments. `-DeviceType HardDisk` (or `DVD`/`Floppy`) lists a collection; `-Id` resolves a specific UUID. These are borrowed handles: dispose each returned object when finished. Disposing them releases the COM reference but does not close or unregister the registered medium.

## Release-neutral host information

Use the `Info` commands when you want ordinary managed .NET objects instead of release-specific COM interfaces:

```powershell
$hostInfo = Get-VBoxHostInfo
$hostInfo | Format-List ProcessorCount, ProcessorCoreCount, ProcessorOnlineCoreCount, MemorySize, MemoryAvailable, OperatingSystem, OSVersion

$systemInfo = Get-VBoxSystemPropertiesInfo
$systemInfo | Format-List MinGuestRAM, MaxGuestRAM, MinGuestVRAM, MaxGuestVRAM, InfoVDSize, FreeDiskSpaceWarning, FreeDiskSpacePercentWarning, FreeDiskSpaceError, FreeDiskSpacePercentError, LogHistoryCount, MinGuestCPUCount, MaxGuestCPUCount, DefaultMachineFolder, DefaultHardDiskFormat, LoggingLevel, VRDEAuthLibrary, WebServiceAuthLibrary, DefaultVRDEExtPack, AutostartDatabasePath, DefaultAdditionsISO, DefaultFrontend, ProxyURL
```

These snapshots are read-only and release-neutral across the supported 6.1, 7.0, 7.1 and 7.2 runtime adapters. The four `FreeDiskSpace*` threshold properties are nullable: some VirtualBox COM servers expose the generated members but return `E_NOTIMPL`; those values are reported as `$null`, while other failing HRESULTs remain exceptions. `Get-VBoxHost` and `Get-VBoxSystemProperties` remain available for callers that need the underlying COM objects.

## Accessing generated Main API interfaces

`Get-VBoxComInterface` provides a release-aware escape hatch to the generated COM contracts when a high-level cmdlet is not yet available. It resolves the interface from the connection's selected 6.1, 7.0, 7.1 or 7.2 contract and returns a disposable `ComObjectLease<T>` with an independently owned COM reference.

```powershell
$connection = Connect-VirtualBox -ApiVersion '7.2.24'
$machine = Get-VBoxMachine -Name 'Development' -Connection $connection
$machineApi = Get-VBoxComInterface -InputObject $machine -InterfaceName IMachine -Connection $connection
try {
    $machineApi.Value.Name
} finally {
    $machineApi.Dispose()
}

$hostApi = Get-VBoxComInterface -InputObject $connection -ObjectKind Host -InterfaceName IHost
try {
    $hostApi.Value.OSVersion
} finally {
    $hostApi.Dispose()
}
```

`-InterfaceName` is the generated interface name without its namespace (for example `IVirtualBox`, `IMachine`, `IMedium`, `IHost` or `ISystemProperties`). When `-InputObject` is a connection, `-ObjectKind` selects `Root`, `Host` or `SystemProperties`.

## Typed child COM interfaces

For common child objects such as network adapters, use `Get-VBoxNetworkAdapterInterface`. It calls the release-specific `IMachine.GetNetworkAdapter` method through the generated C# interface rather than PowerShell's late-bound COM binder, and returns an independently owned `ComObjectLease<T>`:

For ordinary configuration reads, prefer the release-neutral snapshot cmdlet. It avoids PowerShell's late-bound COM dispatch for `out` parameters:

```powershell
$adapter = Get-VBoxNetworkAdapter -Machine $machine -Slot 0
$adapter.Enabled
$adapter.MACAddress
$adapter.AttachmentType
```

When direct access to the generated COM interface is required, acquire a disposable lease and do not forget to release it:

```powershell
$adapterLease = Get-VBoxNetworkAdapterInterface -Machine $machine -Slot 0 -Connection $connection
try {
    [Runtime.InteropServices.Marshal]::IsComObject($adapterLease.Value)
} finally {
    $adapterLease.Dispose()
}
```

Use the C# example below for direct calls to COM methods with `out` parameters; it invokes the generated interface strongly typed rather than through PowerShell's late-bound binder.

Storage controllers expose release-neutral snapshots through `Get-VBoxStorageController` and independently owned COM leases through `Get-VBoxStorageControllerInterface`. The interface cmdlet supports lookup by name or by bus and instance:

```powershell
$controller = Get-VBoxStorageController -Machine $machine | Select-Object -First 1
$controllerLease = Get-VBoxStorageControllerInterface -Machine $machine `
    -Name $controller.Name -Connection $connection
try {
    [Runtime.InteropServices.Marshal]::IsComObject($controllerLease.Value)
} finally {
    $controllerLease.Dispose()
}

$bus = [Enum]::Parse([VirtualBox.Runtime.VirtualBoxStorageBus], $controller.Bus, $true)
$controllerLease = Get-VBoxStorageControllerInterface -Machine $machine `
    -Bus $bus -Instance $controller.Instance -Connection $connection
try {
    [Runtime.InteropServices.Marshal]::IsComObject($controllerLease.Value)
} finally {
    $controllerLease.Dispose()
}
```

The runtime API is also available directly in C#. Use an interface from the same release family as the machine:

```csharp
using var adapterLease = machine.GetNetworkAdapterInterface<
    VirtualBox.Interop.V7_2_24.INetworkAdapter>(0);

var hresult = adapterLease.Value.Enabled(out var enabled);
System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hresult);
Console.WriteLine(enabled != 0);

using var controllerLease = machine.GetStorageControllerInterface<
    VirtualBox.Interop.V7_2_24.IStorageController>("SATA Controller");
var controllerHresult = controllerLease.Value.PortCount(out var portCount);
System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(controllerHresult);
Console.WriteLine(portCount);
```

## USB controllers

`Get-VBoxMachineUsbController` returns release-neutral USB controller snapshots. Use the add and interface commands when direct COM access is required; all returned leases must be disposed:

```powershell
$name = 'USB Controller 1'
$controllerLease = Add-VBoxMachineUsbController -Machine $machine -Name $name `
    -Type ([VirtualBox.Runtime.VirtualBoxUsbControllerType]::XHCI) -Connection $connection
try {
    [Runtime.InteropServices.Marshal]::IsComObject($controllerLease.Value)
} finally {
    $controllerLease.Dispose()
}

$controllerLease = Get-VBoxMachineUsbControllerInterface -Machine $machine `
    -Name $name -Connection $connection
try {
    [Runtime.InteropServices.Marshal]::IsComObject($controllerLease.Value)
} finally {
    $controllerLease.Dispose()
}

Get-VBoxMachineUsbControllerCount -Machine $machine -Type ([VirtualBox.Runtime.VirtualBoxUsbControllerType]::XHCI)
Remove-VBoxMachineUsbController -Machine $machine -Name $name
```

The C# runtime exposes the same release-aware operations:

```csharp
const string name = "USB Controller 1";
using (var added = machine.AddUsbControllerInterface<
    VirtualBox.Interop.V7_2_24.IUSBController>(name, VirtualBox.Runtime.VirtualBoxUsbControllerType.XHCI))
{
    var hresult = added.Value.Type(out var type);
    System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hresult);
}

using (var queried = machine.GetUsbControllerInterface<
    VirtualBox.Interop.V7_2_24.IUSBController>(name))
{
    var hresult = queried.Value.Type(out var type);
    System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hresult);
}

var controllerCount = machine.GetUsbControllerCountByType(VirtualBox.Runtime.VirtualBoxUsbControllerType.XHCI);
Console.WriteLine(controllerCount);
machine.RemoveUsbController(name);
```

## Converting owned COM interface pointers

Generated interop methods expose interface out-parameters as `IntPtr` so native reference ownership stays explicit. `ConvertTo-VBoxComInterface` consumes exactly one owned interface reference and returns a disposable, release-specific lease. For example, this obtains an owned `IMachine` pointer from a COM object and transfers it to the converter:

```powershell
$machineLease = Get-VBoxComInterface -InputObject $machine -InterfaceName IMachine -Connection $connection
$convertedLease = $null
try {
    $profile = [VirtualBox.Runtime.VirtualBoxReleaseProfile]::Resolve($connection.Version)
    $interopAssembly = [AppDomain]::CurrentDomain.GetAssemblies() |
        Where-Object { $_.GetName().Name -eq 'VirtualBox.Interop' } |
        Select-Object -First 1
    $machineType = $interopAssembly.GetType(($profile.InteropNamespace + '.IMachine'), $false, $false)
    $ownedPointer = [VirtualBox.Runtime.ComObjectMarshaller]::GetInterfacePointer(
        $machineLease.Value, $machineType)
    $convertedLease = ConvertTo-VBoxComInterface -Pointer $ownedPointer `
        -InterfaceName IMachine -Connection $connection
    $convertedLease.Value.Name
} finally {
    if ($null -ne $convertedLease) { $convertedLease.Dispose() }
    $machineLease.Dispose()
}
```

Only pass a non-zero owned interface pointer returned by a generated COM method or `ComObjectMarshaller.GetInterfacePointer`. Do not pass borrowed pointers or call `Marshal.Release` after conversion. On Windows, the command releases the pointer if validation fails before marshalling begins.

## Medium cloning

`Copy-VBoxMedium` maps to `IMedium.CloneTo` and can create a differencing clone by supplying `-Parent`. `Copy-VBoxMediumBase` maps to `IMedium.CloneToBase` and creates a full base-image clone. `Resize-VBoxMediumClone` maps to `IMedium.ResizeAndCloneTo`, which is available from VirtualBox 7.0 onward (VirtualBox 6.1 reports `NotSupportedException`).

These operations are asynchronous. Keep the source, target and optional parent medium handles open until the progress operation completes. `VirtualBoxProgress.Dispose()` does not wait for medium clone operations; call `WaitForCompletion()` explicitly before disposing the progress handle:

```powershell
$progress = Copy-VBoxMedium -Medium $source -Target $target -Parent $parent -Variant Standard
try {
    $progress.WaitForCompletion()
}
finally {
    $progress.Dispose()
}

$baseCloneProgress = Copy-VBoxMediumBase -Medium $source -Target $baseTarget
try {
    $baseCloneProgress.WaitForCompletion()
}
finally {
    $baseCloneProgress.Dispose()
}

# VirtualBox 7.0 and later
$resizeCloneProgress = Resize-VBoxMediumClone -Medium $source -Target $resizedTarget -LogicalSize 16777216
try {
    $resizeCloneProgress.WaitForCompletion()
}
finally {
    $resizeCloneProgress.Dispose()
}
```

## Medium read and write locks

`Lock-VBoxMediumRead` and `Lock-VBoxMediumWrite` return a disposable `VirtualBoxMediumLock` for the `IToken` returned by the VirtualBox Main API. Read locks are shared; write locks are exclusive. Dispose the handle with `Unlock-VBoxMedium` (or call its `.Dispose()` method) when the protected operation is complete:

```powershell
$readLock = Lock-VBoxMediumRead -Medium $medium
try {
    # Inspect the medium while the read lock is held.
}
finally {
    Unlock-VBoxMedium -Lock $readLock
}

$writeLock = Lock-VBoxMediumWrite -Medium $medium
try {
    # Perform the operation that requires exclusive access.
}
finally {
    Unlock-VBoxMedium -Lock $writeLock
}
```

A medium cannot be disposed while one or more lock handles remain active; `VirtualBoxMedium.Dispose()` throws until those handles are released. The lock handle calls `IToken.Abandon()` and releases its owned COM reference. If a handle is abandoned without explicit disposal, its finalizer makes a best-effort `IToken.Abandon()` attempt. Do not rely on finalization for timely unlock: the API reference-count fallback can trigger asynchronous cleanup. Explicit `Unlock-VBoxMedium` is required for deterministic release. If `Unlock-VBoxMedium` reports an `Abandon()` failure, the handle remains active (`IsDisposed` is false) and can be retried; the medium remains protected from disposal.

## Finding an attached medium

`Get-VBoxMedium` obtains a live medium handle from a machine's storage-controller attachment. It uses the machine's controller name, port and device slot, so it works for media already registered with VirtualBox; use `Open-VBoxMedium` when opening a medium by location instead. The returned attachment handle is borrowed: disposing it releases its COM reference without closing or detaching the medium.

```powershell
$attachment = $machine.GetMediumAttachments()[0]
$medium = Get-VBoxMedium -Machine $machine -ControllerName $attachment.Controller `
    -ControllerPort $attachment.Port -Device $attachment.Device
try {
    $medium.Location
} finally {
    $medium.Dispose()
}
```

Machine, medium and progress handles use their synchronized `GetInterface<T>` methods; existing `ComObjectLease<T>` values use `QueryInterface<T>`, and other COM runtime-callable wrappers use the lease factory. Pass `-Connection` when there is no default connection. Always dispose the returned lease. Disposing a `VirtualBoxMedium` still closes the medium even if a separate interface lease exists.

This exposes the generated low-level COM surface; it does not claim that every interface has a release-neutral managed adapter or dedicated PowerShell cmdlet. The interface's method ABI and any `SAFEARRAY`, `VARIANT`, callback and ownership requirements remain those of the generated contract.

## API coverage and current limitations

This is an incremental high-level command layer, not yet a complete cmdlet projection of the VirtualBox Main API. The versioned low-level interop assemblies contain generated COM contracts for the supported release baselines, while the managed runtime adapters and PowerShell commands currently cover a smaller, explicitly implemented subset. The generated interface inventory must not be confused with callable, release-neutral wrappers.

The current release-family support is 6.1, 7.0, 7.1 and 7.2. COM automation requires Windows and a matching registered VirtualBox installation. Linux CI validates compilation, generator behavior and module packaging; it does not provide COM automation.

Remaining work for a complete Main API SDK includes release-neutral wrappers and adapter mappings for the remaining COM interfaces, snapshot tree and metadata traversal, broader machine configuration and mutation, network/device operations, fuller host and system-property projections, event handling, corresponding PowerShell cmdlets, and exhaustive per-release integration coverage. The current machine configuration, storage inventory and extra-data reads are selected read-only slices, not complete projections of those interfaces. Features should be considered supported only when their ABI mappings, tests and documentation are present.

## Machine configuration metadata

`Get-VBoxMachineConfiguration` returns a release-neutral snapshot of hardware compatibility version and UUID, memory balloon target, CPU hot-plug and page-fusion flags, CPUID portability, snapshot count, last state-change timestamp, saved-state path and log directory. The timestamp is exposed as a `DateTimeOffset` in UTC. These are read-only snapshots; configuration changes remain explicit operations on the underlying VirtualBox API.

```powershell
Get-VBoxMachine | Get-VBoxMachineConfiguration | Format-List *
```

## Machine extra data

`Get-VBoxMachineExtraData` reads machine extra-data without changing machine configuration. By default it returns all key/value pairs; use `-Key` to retrieve one value or `-KeysOnly` to enumerate keys. A missing value is represented by an empty string.

```powershell
# Enumerate keys
Get-VBoxMachine | Get-VBoxMachineExtraData -KeysOnly

# Read one value
Get-VBoxMachine -Name 'BuildAgent' | Get-VBoxMachineExtraData -Key 'GUI/LastCloseAction'

# Read all values for each machine
Get-VBoxMachine | Get-VBoxMachineExtraData
```

The managed API intentionally exposes these operations as read-only. Writing extra-data is not exposed until its VirtualBox machine-state and persistence requirements are covered by the session/locking layer.

## Machine groups

`Get-VBoxMachineGroups` returns the group paths assigned to each machine. It uses the release-neutral `VirtualBoxMachine.GetGroups()` API and preserves the original machine object in each result.

```powershell
Get-VBoxMachine | Get-VBoxMachineGroups
```


## Create and register machines

Creation produces an unregistered definition. Registration is an explicit second step:

```powershell
$machine = New-VBoxMachine -Name 'Build VM' -OSTypeId 'Ubuntu_64' -Group '/Development'
Register-VBoxMachine -Machine $machine
```

Both commands support `-WhatIf` and `-Confirm`. `New-VBoxMachine` accepts `-SettingsFile`, `-Group`, `-Flags` and `-PlatformArchitecture` (`Host`, `X86` or `ARM`). `Host` resolves to the host architecture on 7.1/7.2; 6.1/7.0 accept only the `Host` default because their API signatures have no platform parameter. Encrypted machine creation is not yet exposed. Dispose the returned machine object when finished.


`Remove-VBoxMachine` supports `-WhatIf`/`-Confirm` and returns asynchronous cleanup progress. Its default `UnregisterOnly` mode preserves media; `-CleanupMode Full` is destructive and can delete attached media.

Set-VBoxMachine batches the supplied configuration changes (including -VRAMSize, in megabytes) and calls SaveSettings() once; it supports -WhatIf, -Confirm and -PassThru.

### Destructive medium merge

`Merge-VBoxMedium -Medium $source -Target $base` merges a differencing medium into its target. This is destructive: VirtualBox deletes the source and intermediate differencing media. The cmdlet uses high-impact `-Confirm` and supports `-WhatIf`. The source wrapper is invalidated only after the operation succeeds; disposing the returned progress object waits for completion. Keep the target open and dispose any other wrappers for affected chain media.
