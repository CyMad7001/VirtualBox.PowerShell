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
$machines | Format-Table Name, Id, State, CPUCount, MemorySize

# Look up a machine by its VirtualBox UUID (exact match).
Get-VBoxMachine -Id '01234567-89ab-cdef-0123-456789abcdef'

# Filter inventory by the VirtualBox machine state (case-insensitive).
Get-VBoxMachine -State Running
Get-VBoxMachine -State PoweredOff

# Filter by the VirtualBox guest operating-system type identifier.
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
- `Get-VBoxVersion`, `Get-VBoxMachine` (supports `-Name` and `-State` filters), `Get-VBoxMachineSummary`
- `Get-VBoxHost`, `Get-VBoxSystemProperties`
- `Start-VBoxMachine`, `Stop-VBoxMachine`, `Suspend-VBoxMachine`, `Resume-VBoxMachine`, `Reset-VBoxMachine`, `Send-VBoxPowerButton`, `Send-VBoxSleepButton`
- `Save-VBoxMachineState`, `New-VBoxSnapshot`, `Remove-VBoxSnapshot`, `Wait-VBoxOperation`

This is the initial command layer, not yet a complete cmdlet projection of the VirtualBox Main API. The versioned low-level interop assemblies expose generated COM interfaces for the supported release baselines; high-level managed wrappers and cmdlets for the remaining Main API members are still being added.
